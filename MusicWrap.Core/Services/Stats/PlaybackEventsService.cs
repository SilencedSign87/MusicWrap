using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using System.Threading.Channels;
using TagLib.Ape;

namespace MusicWrap.Core.Services.Stats
{
    public sealed class PlaybackEventsService : IAsyncDisposable
    {
        private readonly Channel<PlaybackEvent> _channel;
        private readonly Task _worker;
        private readonly PlaybackEventWorker _processor;
        private long _droppedEvents;

        public long DroppedEvents => Interlocked.Read(ref _droppedEvents);

        public PlaybackEventsService(PlaybackEventWorker processor)
        {
            _processor = processor;

            _channel = Channel.CreateBounded<PlaybackEvent>(
                new BoundedChannelOptions(2000)
                {
                    SingleReader = true,
                    SingleWriter = false,
                    FullMode = BoundedChannelFullMode.Wait,
                    AllowSynchronousContinuations = false
                });

            _worker = Task.Run(ProcessAsync);
        }

        public bool Publish(PlaybackEvent playbackEvent)
        {
            if (_channel.Writer.TryWrite(playbackEvent))
                return true;

            Interlocked.Increment(ref _droppedEvents);

            return false;
        }

        private async Task ProcessAsync()
        {
            await _processor.RunAsync(_channel.Reader);
        }

        public async ValueTask DisposeAsync()
        {
            _channel.Writer.TryComplete();

            await _worker.ConfigureAwait(false);
        }
    }

    public sealed class PlaybackEventWorker
    {
        private readonly string _connectionString;
        private readonly ILogger _logger;
        private const int BatchSize = 100;
        private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(5);

        static PlaybackEventWorker()
        {
            SQLitePCL.Batteries_V2.Init();
        }

        public PlaybackEventWorker(string connectionString, ILogger<PlaybackEventWorker> logger)
        {
            _connectionString = connectionString;
            _logger = logger;
        }

        public async Task RunAsync(ChannelReader<PlaybackEvent> reader)
        {
            try
            {


                await using var connection = new SqliteConnection(_connectionString);

                await connection.OpenAsync();

                await PlaybackEventWorker.InitializeDatabaseAsync(connection);

                var batch = new List<PlaybackEvent>(BatchSize);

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
            catch(Exception ex)
            {
                _logger.LogError(ex, "Error occurred while processing playback events");
            }
        }

        private async Task FlushSafelyAsync(SqliteConnection connection, List<PlaybackEvent> batch)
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

        private async Task PersistBatchAsync(SqliteConnection connection, List<PlaybackEvent> batch)
        {
            await using var transaction = await connection.BeginTransactionAsync();

            await using var command = connection.CreateCommand();

            command.Transaction = (SqliteTransaction)transaction;

            command.CommandText = """
                INSERT OR IGNORE INTO playback_events
                (
                    event_type,
                    track_id,
                    timestamp,
                    position_ms
                )
                VALUES
                (
                    $type,
                    $track,
                    $timestamp,
                    $position
                );
                """;

            var type = command.Parameters.Add("$type", SqliteType.Integer);
            var track = command.Parameters.Add("$track", SqliteType.Integer);
            var timestamp = command.Parameters.Add("$timestamp", SqliteType.Integer);
            var position = command.Parameters.Add("$position", SqliteType.Integer);

            foreach (var item in batch)
            {
                type.Value = (int)item.Type;
                track.Value = item.TrackId;
                timestamp.Value = item.Timestamp;
                position.Value = (object?)item.PositionMs ?? DBNull.Value;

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
