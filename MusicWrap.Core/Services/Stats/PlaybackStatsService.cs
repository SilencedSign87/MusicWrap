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

        public async Task<PlaybackResumeResponse> GetRecentHistory(int page = 0, int pageSize = 10, DateTime? since = null, DateTime? until = null)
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

            return new PlaybackResumeResponse(
                History: result,
                TotalPages: totalPages,
                CurrentPage: page
                );
        }

    }
    public sealed record PlaybackResumeResponse(
        IReadOnlyList<PlaybackHistoryEntry> History,
        int TotalPages,
        int CurrentPage
        );
    public sealed record PlaybackHistoryEntry(
        int Index,
        DateTime PlayedAt,
        int TrackId);
    public sealed record PlaybackResume(
        int PlaytimeSeconds,
        int PlaybackCount,

        int UniqueSongsPlayed,
        int UniqueAlbumsPlayed,
        int UniqueArtistsPlayed,
        int UniqueGenresPlayed,

        int NewSongsPlayed,
        int NewAlbumsPlayed,
        int NewArtistsPlayed,
        int NewGenresPlayed
        );

    public sealed record PlaytimeDuple(
        int TimeIndex, // 0-23 for hours, 0-6 for days of the week, 1-12 for months
        int PlaytimeSeconds
        );
}
