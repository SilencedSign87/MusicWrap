using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Services.Library;
using MusicWrap.Data.Library.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace MusicWrap.Core.Services.Stats
{
    public class PlaybackStatsService
    {
        private readonly string _connectionString;
        private readonly ILogger<PlaybackStatsService> _logger;

        public PlaybackStatsService(string connectionString, ILogger<PlaybackStatsService> logger)
        {
            _connectionString = connectionString;
            _logger = logger;
        }

        private async Task<SqliteConnection> GetConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            await connection.OpenAsync();
            return connection;
        }

        public async Task<PlaybackResume> GetPlaybackResume(DateTime? since = null, DateTime? until = null)
        {
            using var connection = await GetConnection();
            await PlaybackHistorySchema.EnsureAsync(connection);

            await using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT
                  sum(played_seconds) AS total_playtime,
                  count(track_id) as playcount,
                  count(DISTINCT track_id) as uniquetracks
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until);
                """;
            command.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());

            long playtimeSeconds = 0;
            int playbackCount = 0;
            int uniqueTracks = 0;

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                playtimeSeconds = reader.GetInt64(0);
                playbackCount = (int)reader.GetInt64(1);
                uniqueTracks = (int)reader.GetInt64(2);
            }

            return new PlaybackResume(
                PlaytimeSeconds: playtimeSeconds,
                PlaybackCount: playbackCount,
                UniqueSongsPlayed: uniqueTracks,
                UniqueAlbumsPlayed: 0,
                UniqueArtistsPlayed: 0,
                UniqueGenresPlayed: 0,
                NewSongsPlayed: 0,
                NewAlbumsPlayed: 0,
                NewArtistsPlayed: 0,
                NewGenresPlayed: 0);
        }

        public async Task<PLaybackStatsResponse<PlaybackHistoryEntry>> GetRecentHistory(int page = 0, int pageSize = 10, DateTime? since = null, DateTime? until = null)
        {
            using var connection = await GetConnection();
            await PlaybackHistorySchema.EnsureAsync(connection);

            // Results

            await using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT
                  ROW_NUMBER() OVER (ORDER BY played_at DESC, id) - 1 AS idx,
                  played_at,
                  track_id
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until)
                ORDER BY played_at DESC, id
                LIMIT $pageSize OFFSET $offset;
                """;

            command.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$pageSize", pageSize);
            command.Parameters.AddWithValue("$offset", page * pageSize);

            List<PlaybackHistoryEntry> result = new(pageSize);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                result.Add(new PlaybackHistoryEntry(
                    reader.GetInt32(0),
                    DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(1)).UtcDateTime,
                    reader.GetInt32(2)));
            }

            // Count
            await using var countCommand = connection.CreateCommand();
            
            countCommand.CommandText = """
                SELECT
                    sum(played_seconds) as playtime
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until);
                """;

            countCommand.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            countCommand.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());


            var count = await countCommand.ExecuteScalarAsync();
            if (count is null || count == DBNull.Value)
            {
                throw new InvalidOperationException("Failed to retrieve playback history count");
            }
            var totalPages = (int)Math.Ceiling((double)(long)count / pageSize);

            return new PLaybackStatsResponse<PlaybackHistoryEntry>(
                Data: result,
                TotalPages: totalPages,
                CurrentPage: page
                );
        }

        public async Task<PLaybackStatsResponse<TopTrack>> GetTopPlayedTracks(int page = 0, int pageSize = 10, DateTime? since = null, DateTime? until = null)
        {
            using var connection = await GetConnection();
            await PlaybackHistorySchema.EnsureAsync(connection);

            await using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT
                  track_id,
                  COUNT(*) AS play_count
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until)
                GROUP BY track_id
                ORDER BY play_count DESC, track_id
                LIMIT $pageSize OFFSET $offset;
                """;

            command.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$pageSize", pageSize);
            command.Parameters.AddWithValue("$offset", page * pageSize);

            var result = new List<TopTrack>();
            await using var reader = await command.ExecuteReaderAsync();
            int index = 1;
            while (await reader.ReadAsync())
            {
                result.Add(new TopTrack(
                    index++,
                    reader.GetInt32(0),
                    reader.GetInt32(1)));
            }

            // Count
            await using var countCommand = connection.CreateCommand();
            countCommand.CommandText = """
                SELECT COUNT(*)
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until);
                """;
            countCommand.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            countCommand.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());


            var count = await countCommand.ExecuteScalarAsync();
            if (count is null || count == DBNull.Value)
            {
                throw new InvalidOperationException("Failed to retrieve playback history count");
            }
            var totalPages = (int)Math.Ceiling((double)(long)count / pageSize);

            return new PLaybackStatsResponse<TopTrack>(
                Data: result,
                TotalPages: totalPages,
                CurrentPage: page
                );
        }

    }
    public sealed record PLaybackStatsResponse<T>(
        IReadOnlyList<T> Data,
        int TotalPages,
        int CurrentPage);

    public sealed record PlaybackHistoryEntry(
        int Index,
        DateTime PlayedAt,
        int TrackId);
    public sealed record TopTrack(
        int Index,
        int TrackId,
        int PlayCount
        );
    public sealed record TopArtist(
        int Index,
        int ArtistId,
        int PlayCount
        );
    public sealed record TopAlbum(
        int Index,
        int AlbumId,
        int PlayCount
        );
    public sealed record PlaybackResume(
        long PlaytimeSeconds,
        int PlaybackCount,

        int UniqueSongsPlayed,
        int UniqueAlbumsPlayed,
        int UniqueArtistsPlayed,
        int UniqueGenresPlayed,

        int NewSongsPlayed,
        int NewAlbumsPlayed,
        int NewArtistsPlayed,
        int NewGenresPlayed
        )
    {
        public static PlaybackResume Empty() => new PlaybackResume(
            PlaytimeSeconds: 0,
            PlaybackCount: 0,
            UniqueSongsPlayed: 0,
            UniqueAlbumsPlayed: 0,
            UniqueArtistsPlayed: 0,
            UniqueGenresPlayed: 0,
            NewSongsPlayed: 0,
            NewAlbumsPlayed: 0,
            NewArtistsPlayed: 0,
            NewGenresPlayed: 0
        );
    }
}
