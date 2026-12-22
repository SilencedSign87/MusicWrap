using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Services.Library;

namespace MusicWrap.Core.Services.Stats
{
    public class PlaybackStatsService
    {
        private readonly string _connectionString;
        private readonly ILogger<PlaybackStatsService> _logger;
        private readonly ILibraryService _libraryService;

        public PlaybackStatsService(string connectionString, ILogger<PlaybackStatsService> logger, ILibraryService libraryService)
        {
            _connectionString = connectionString;
            _logger = logger;
            _libraryService = libraryService;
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
                  count(DISTINCT track_id) as uniquetrackcount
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

            using (var reader = await command.ExecuteReaderAsync())
            {
                if (await reader.ReadAsync())
                {
                    playtimeSeconds = reader.GetInt64(0);
                    playbackCount = (int)reader.GetInt64(1);
                    uniqueTracks = (int)reader.GetInt64(2);
                }
            }

            // Library analysis

            command.CommandText = """
                SELECT
                    DISTINCT track_id as uniquetracks
                FROM played_tracks
                    WHERE ($since IS NULL OR played_at >= $since)
                    AND ($until IS NULL OR played_at <= $until);
                """;

            List<int> trackIds = [];
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    trackIds.Add(reader.GetInt32(0));
                }
            }

            var tracks = _libraryService.GetTrackById(trackIds);

            var albumCount = tracks.Select(t => t.AlbumId).ToList()?.Distinct().Count();
            var artistsCount = tracks.SelectMany(t => t.ArtistIds)?.Distinct().Count();
            var genresCount = tracks.SelectMany(t => t.GenreIds)?.Distinct().Count();

            return new PlaybackResume(
                PlaytimeSeconds: playtimeSeconds,
                PlaybackCount: playbackCount,
                UniqueSongsPlayed: uniqueTracks,
                UniqueAlbumsPlayed: albumCount ?? 0,
                UniqueArtistsPlayed: artistsCount ?? 0,
                UniqueGenresPlayed: genresCount ?? 0,
                NewSongsPlayed: 0,
                NewAlbumsPlayed: 0,
                NewArtistsPlayed: 0,
                NewGenresPlayed: 0);
        }

        public async Task<PLaybackStatsResponse<IReadOnlyList<PlaybackHistoryEntry>>> GetRecentHistory(int page = 0, int pageSize = 10, DateTime? since = null, DateTime? until = null)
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

            return new PLaybackStatsResponse<IReadOnlyList<PlaybackHistoryEntry>>(
                Data: result,
                TotalPages: totalPages,
                CurrentPage: page
                );
        }

        public async Task<TopPlayedResult> GetTopPlayed(int pageSize = 10, DateTime? since = null, DateTime? until = null)
        {
            using var connection = await GetConnection();
            await PlaybackHistorySchema.EnsureAsync(connection);

            await using var command = connection.CreateCommand();

            // Top tracks

            command.CommandText = """
                SELECT
                  track_id,
                  COUNT(*) AS play_count,
                  SUM(played_seconds) AS total_played_seconds
                FROM played_tracks
                WHERE ($since IS NULL OR played_at >= $since)
                  AND ($until IS NULL OR played_at <= $until)
                GROUP BY track_id
                ORDER BY total_played_seconds DESC, play_count
                LIMIT $pageSize;
                """;

            command.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$pageSize", pageSize);


            var topTrackResult = new List<TopTrack>();
            using (var reader = await command.ExecuteReaderAsync())
            {
                int index = 1;
                while (await reader.ReadAsync())
                {
                    topTrackResult.Add(new TopTrack(
                        Index: index++,
                        TrackId: reader.GetInt32(0),
                        PlayCount: reader.GetInt32(1),
                        PlayedSeconds: reader.GetInt32(2))
                        );
                }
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

            // Tops 

            command.Parameters.Clear();

            command.CommandText = """
                    SELECT
                        track_id,
                        COUNT(*) AS play_count,
                        SUM(played_seconds) AS total_played_seconds
                    FROM played_tracks
                    WHERE ($since IS NULL OR played_at >= $since)
                        AND ($until IS NULL OR played_at <= $until)
                    GROUP BY track_id
                    ORDER BY total_played_seconds DESC, play_count;
            """;

            command.Parameters.AddWithValue("$since",
                since is null ? DBNull.Value : new DateTimeOffset(since.Value.ToUniversalTime()).ToUnixTimeMilliseconds());
            command.Parameters.AddWithValue("$until",
                until is null ? DBNull.Value : new DateTimeOffset(until.Value.ToUniversalTime()).ToUnixTimeMilliseconds());

            List<int> trackIds = [];

            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    trackIds.Add(reader.GetInt32(0));
                }
            }


            var tracks = _libraryService.GetTrackById(trackIds);

            // Top albums
            var albumids = tracks.Select(t => t.AlbumId).Distinct().ToList();
            List<TopAlbum> topAlbumResult = [];
            for (int i = 0; i < albumids.Count; i++)
            {
                var item = albumids[i];
                topAlbumResult.Add(new(
                    Index: i + 1,
                    AlbumId: item,
                    TracksPlayed: tracks.Select(t => t.AlbumId == item).Count()
                ));
            }

            // Top Artists
            var artistids = tracks.SelectMany(t => t.ArtistIds).Distinct().ToList();
            List<TopArtist> topArtistResult = [];
            for (int i = 0; i < artistids.Count; i++)
            {
                var item = artistids[i];
                topArtistResult.Add(new(
                    Index: i + 1,
                    ArtistId: item,
                    PlayCount: tracks.Select(t => t.ArtistIds.Contains(item)).Count()
                ));
            }

            return new TopPlayedResult(
                    TopTracks: topTrackResult,
                    TopAlbums: topAlbumResult.Count > pageSize * 2 ? topAlbumResult[..(pageSize * 2)] : topAlbumResult,
                    TopArtists: topArtistResult.Count > pageSize * 2 ? topArtistResult[..(pageSize * 2)] : topArtistResult
                );
        }

        public async Task GetListeningHeatMap(DateTime since, DateTime until)
        {
            
        }
    }
    public sealed record PLaybackStatsResponse<T>(
        T Data,
        int TotalPages,
        int CurrentPage);

    public sealed record PlaybackHistoryEntry(
        int Index,
        DateTime PlayedAt,
        int TrackId);
    public sealed record TopPlayedResult(
        IReadOnlyList<TopTrack> TopTracks,
        IReadOnlyList<TopAlbum> TopAlbums,
        IReadOnlyList<TopArtist> TopArtists
        );
    public record TopTrack(
        int Index,
        int TrackId,
        int PlayCount,
        int PlayedSeconds
        );
    public record TopArtist(
        int Index,
        int ArtistId,
        int PlayCount
        );
    public record TopAlbum(
        int Index,
        int AlbumId,
        int TracksPlayed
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

    public sealed record HeatMapData(
        string XName,
        string YName,
        IReadOnlyList<IReadOnlyList<HeatMapPoint>> Data
    );

    public sealed record HeatMapPoint(
        string label,
        int Seconds,
        int PlayCound
    );
}
