using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System.Threading.Channels;
using TagLib.Ape;

namespace MusicWrap.Core.Services.Stats
{
    public sealed class PlaybackHistoryService : IAsyncDisposable
    {
        private readonly Channel<PlayedTrackEvent> _channel;
        private readonly Task _worker;

        private readonly PlaybackHistoryWriter _writer;
        private long _droppedEvents;

        public long DroppedEvents => Interlocked.Read(ref _droppedEvents);

        public PlaybackHistoryService(PlaybackHistoryWriter processor)
        {
            _writer = processor;

            _channel = Channel.CreateBounded<PlayedTrackEvent>(
                new BoundedChannelOptions(2000)
                {
                    SingleReader = true,
                    SingleWriter = false,
                    FullMode = BoundedChannelFullMode.Wait,
                    AllowSynchronousContinuations = false
                });

            _worker = Task.Run(() => _writer.RunAsync(_channel.Reader));
        }

        public bool Publish(PlayedTrackEvent playbackEvent)
        {
            if (_channel.Writer.TryWrite(playbackEvent))
                return true;

            Interlocked.Increment(ref _droppedEvents);

            return false;
        }

        public async ValueTask DisposeAsync()
        {
            _channel.Writer.TryComplete();

            await _worker.ConfigureAwait(false);
        }
    }

    public sealed class PlaybackHistoryWriter
    {
        private readonly string _connectionString;
        private readonly ILogger _logger;
        private const int BatchSize = 100;
        private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(5);

        static PlaybackHistoryWriter() => SQLitePCL.Batteries_V2.Init();


        public PlaybackHistoryWriter(string connectionString, ILogger<PlaybackHistoryWriter> logger)
        {
            _connectionString = connectionString;
            _logger = logger;
        }

        public async Task RunAsync(ChannelReader<PlayedTrackEvent> reader)
        {
            try
            {
                await using var connection = new SqliteConnection(_connectionString);
                await connection.OpenAsync();
                await PlaybackHistorySchema.EnsureAsync(connection);

                var batch = new List<PlayedTrackEvent>(BatchSize);

                using var timer = new PeriodicTimer(FlushInterval);

                var readTask = reader.WaitToReadAsync().AsTask();
                var timerTask = timer.WaitForNextTickAsync().AsTask();

                while (true)
                {
                    var completed = await Task.WhenAny(readTask, timerTask);

                    if (completed == readTask)
                    {
                        if (!await readTask) break;

                        while (batch.Count < BatchSize && reader.TryRead(out var item))
                        {
                            batch.Add(item);
                        }

                        if (batch.Count >= BatchSize)
                        {
                            await FlushSafelyAsync(connection, batch);
                        }

                        readTask = reader.WaitToReadAsync().AsTask();
                    }
                    if (completed == timerTask)
                    {
                        if (!await timerTask) break;
                        if (batch.Count > 0)
                        {
                            await FlushSafelyAsync(connection, batch);
                        }

                        timerTask = timer.WaitForNextTickAsync().AsTask();
                    }
                }

                if (batch.Count > 0)
                {
                    await FlushSafelyAsync(connection, batch);

                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while processing playback events");
            }
        }

        private async Task FlushSafelyAsync(SqliteConnection connection, List<PlayedTrackEvent> batch)
        {
            if (batch.Count == 0) return;

            try
            {
                await PersistBatchAsync(connection, batch);

                batch.Clear();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error occurred while persisting batch of playback events");
                // keep batch for next cycle
            }
        }

        private async Task PersistBatchAsync(SqliteConnection connection, List<PlayedTrackEvent> batch)
        {
            await using var transaction = await connection.BeginTransactionAsync();

            await using var command = connection.CreateCommand();

            command.Transaction = (SqliteTransaction)transaction;

            command.CommandText = """
                INSERT INTO played_tracks (track_id, played_seconds, played_at)
                VALUES ($track, $playedSeconds, $playedAt);
                """;

            var track = command.Parameters.Add("$track", SqliteType.Integer);
            var playedSeconds = command.Parameters.Add("$playedSeconds", SqliteType.Integer);
            var playedAt = command.Parameters.Add("$playedAt", SqliteType.Integer);

            foreach (var item in batch)
            {
                track.Value = item.TrackId;
                playedSeconds.Value = item.PlayedSeconds;
                playedAt.Value = item.Timestamp;
                await command.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
        }

        private static async Task InitializeDatabaseAsync(SqliteConnection connection)
        {
            using var command = connection.CreateCommand();

            command.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA busy_timeout=5000;

                CREATE TABLE IF NOT EXISTS playback_events (
                    id INTEGER PRIMARY KEY,
                    event_type INTEGER NOT NULL,
                    track_id INTEGER NOT NULL,
                    timestamp INTEGER NOT NULL,
                    position_ms INTEGER
                );

                CREATE INDEX IF NOT EXISTS idx_events_track
                ON playback_events(track_id);

                CREATE INDEX IF NOT EXISTS idx_events_timestamp
                ON playback_events(timestamp);
                """;

            await command.ExecuteNonQueryAsync();
        }
    }
}
