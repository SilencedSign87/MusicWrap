using Microsoft.Data.Sqlite;

namespace MusicWrap.Core.Services.Stats
{
    public sealed record PlayedTrackEvent(
        int TrackId,
        long Timestamp,
        int PlayedSeconds)
    {
        public static PlayedTrackEvent Create(int trackId, int playedSeconds)
            => new(
                trackId,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                playedSeconds);
    }

    internal static class PlaybackHistorySchema
    {
        public static async Task EnsureAsync(SqliteConnection connection)
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                PRAGMA journal_mode=WAL;
                PRAGMA synchronous=NORMAL;
                PRAGMA busy_timeout=5000;

                CREATE TABLE IF NOT EXISTS played_tracks (
                    id INTEGER PRIMARY KEY,
                    track_id INTEGER NOT NULL,
                    played_seconds INTEGER NOT NULL DEFAULT 10,
                    played_at INTEGER NOT NULL
                );

                CREATE INDEX IF NOT EXISTS idx_played_tracks_played_at ON played_tracks(played_at);
                CREATE INDEX IF NOT EXISTS idx_played_tracks_track_id ON played_tracks(track_id);
                """;
            await command.ExecuteNonQueryAsync();
        }
    }
}