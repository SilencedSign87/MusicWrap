using Microsoft.Extensions.Logging;
using SQLitePCL;
using YouTubeMusicAPI.Client;
using YouTubeMusicAPI.Models.Info;
using YouTubeMusicAPI.Models.Search;

namespace MusicWrap.Core.Services.Youtube
{
    public class YoutubeMusicEngine
    {
        private readonly int _maxResultsPerPage = 10;
        private readonly ILogger<YoutubeMusicEngine> _logger;
        private readonly YouTubeMusicClient _client;

        public YoutubeMusicEngine(ILogger<YoutubeMusicEngine> logger, ILogger<YouTubeMusicClient> clientLogger)
        {
            _logger = logger;
            _client = new YouTubeMusicClient(clientLogger);
        }

        public async Task<YoutubeServiceGenenralSearchResult> SearchResultsAsync(string query, CancellationToken ct = default)
        {
            IReadOnlyList<SearchResult> tracks = await SearchAsync(query, SearchCategory.Songs, ct);
            IReadOnlyList<SearchResult> albums = await SearchAsync(query, SearchCategory.Albums, ct);
            IReadOnlyList<SearchResult> artists = await SearchAsync(query, SearchCategory.Artists, ct);
            IReadOnlyList<SearchResult> playlists = await SearchAsync(query, SearchCategory.CommunityPlaylists, ct);
            IReadOnlyList<SearchResult> videos = await SearchAsync(query, SearchCategory.Videos, ct);

            return new YoutubeServiceGenenralSearchResult(
                TopResult: YoutubeMusicEngine.GetTopResult([.. tracks, .. albums, .. artists, .. playlists, .. videos], query),
                Tracks: tracks,
                Albums: albums,
                Artists: artists,
                Playlists: playlists,
                Videos: videos
            );
        }

        public async Task<IReadOnlyList<SearchResult>> SearchAsync(string query, SearchCategory? category = null, CancellationToken ct = default)
        {
            var searchResults = _client.SearchAsync(query, category);
            try
            {
                var results = await searchResults.FetchItemsAsync(0, _maxResultsPerPage, ct);
                return results;
            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Error occurred while searching for '{Query}' in category '{Category}'", query, category);
                return [];
            }
        }

        public async Task<ArtistInfo?> GetArtistInfoAsync(string id, CancellationToken cancellationToken)
        {
            try
            {
                return await _client.GetArtistInfoAsync(id, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting artist info for '{BrowseId}'", id);
                return null;
            }
        }

        private static SearchResult? GetTopResult(IReadOnlyList<SearchResult> results, string query)
        {
            return results
                .OrderByDescending(r => YoutubeMusicEngine.CalculateScore(r.Name, r.Category, query))
                .FirstOrDefault();
        }
        private static int CalculateScore(string text, SearchCategory category, string query)
        {
            double result = 0;
            if (text.Equals(query, StringComparison.OrdinalIgnoreCase))
                result = 100; // Exact match
            if (text.StartsWith(query, StringComparison.OrdinalIgnoreCase))
                result = 75;  // Prefix match
            if (text.Contains(" " + query, StringComparison.OrdinalIgnoreCase))
                result = 50;  // Start of a secondary word
            if (text.Contains(query, StringComparison.OrdinalIgnoreCase))
                result = 25;  // Substring anywhere

            switch (category)
            {
                case SearchCategory.Artists:
                    result *= 2; // Artists are less important than songs
                    break;
                case SearchCategory.Albums:
                    result *= 1.5; // Songs are more important
                    break;
                case SearchCategory.Songs:
                    result *= 1.2; // Albums are less important than songs
                    break;
                case SearchCategory.CommunityPlaylists:
                    break;
                case SearchCategory.Videos:
                    result *= 0.8; // Videos are less important than songs
                    break;
            }

            return (int)result;
        }
    }

    public sealed record YoutubeServiceGenenralSearchResult(
        SearchResult? TopResult,
        IReadOnlyList<SearchResult> Tracks,
        IReadOnlyList<SearchResult> Albums,
        IReadOnlyList<SearchResult> Artists,
        IReadOnlyList<SearchResult> Playlists,
        IReadOnlyList<SearchResult> Videos
        );
}
