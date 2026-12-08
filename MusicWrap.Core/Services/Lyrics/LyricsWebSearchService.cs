using MusicWrap.Data.Library.Models;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;

namespace MusicWrap.Core.Services.Lyrics
{
    public class LyricsWebSearchService : IDisposable
    {
        public static readonly string LRCLIBClientName = "LRCLIB";
        private readonly IHttpClientFactory _httpClientFactory;

        private readonly RateLimiter _rateLimiter = new FixedWindowRateLimiter(
            new FixedWindowRateLimiterOptions
            {
                PermitLimit = 90,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }
            );

        public LyricsWebSearchService(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public async Task<IReadOnlyList<LyricsSearchResult>> SearchLyricsAsync(LyricsSearchQuery query, CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(query.SongTitle);

            var results = await SearchWithLRCLib(query, ct);

            return results
                .OrderByDescending(x => x.MatchScore)
                .ToList();
        }
        public async Task<LyricsSearchResult?> SearchBestMatchAsync(
            LyricsSearchQuery query,
            CancellationToken cancellationToken = default)
        {
            var results = await SearchLyricsAsync(query, cancellationToken);

            return results.FirstOrDefault();
        }

        private async Task<IReadOnlyList<LyricsSearchResult>> SearchWithLRCLib(LyricsSearchQuery query, CancellationToken ct = default)
        {
            using var client = _httpClientFactory.CreateClient(LRCLIBClientName);
            string endpoint;

            if (!string.IsNullOrWhiteSpace(query.ArtistName))
            {
                var parameters = new List<string>
                {
                    $"track_name={Uri.EscapeDataString(query.SongTitle)}",
                    $"artist_name={Uri.EscapeDataString(query.ArtistName)}"
                };

                if (!string.IsNullOrWhiteSpace(query.AlbumName))
                {
                    parameters.Add(
                        $"album_name={Uri.EscapeDataString(query.AlbumName)}");
                }

                if (query.DurationSeconds.HasValue)
                {
                    parameters.Add(
                        $"duration={query.DurationSeconds.Value}");
                }

                endpoint = "api/get?" + string.Join("&", parameters);

                using var response = await SendRequestAsync(client, endpoint, ct);

                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    return await SearchLRCLibFallback(client, query, ct);
                }

                response.EnsureSuccessStatusCode();

                var result = await response.Content.ReadFromJsonAsync<LRCLibDto>(ct);
                return result is null
                    ? []
                    : [MapLRCLibResult(result, query)];

            }

            return await SearchLRCLibFallback(client, query, ct);
        }

        private async Task<IReadOnlyList<LyricsSearchResult>> SearchLRCLibFallback(
           HttpClient client,
           LyricsSearchQuery query,
           CancellationToken cancellationToken)
        {
            var parameters = new List<string>
        {
            $"track_name={Uri.EscapeDataString(query.SongTitle)}"
        };

            if (!string.IsNullOrWhiteSpace(query.ArtistName))
            {
                parameters.Add(
                    $"artist_name={Uri.EscapeDataString(query.ArtistName)}");
            }

            if (!string.IsNullOrWhiteSpace(query.AlbumName))
            {
                parameters.Add(
                    $"album_name={Uri.EscapeDataString(query.AlbumName)}");
            }

            using var response = await SendRequestAsync(
                client,
                "api/search?" + string.Join("&", parameters),
                cancellationToken);

            response.EnsureSuccessStatusCode();

            var results = await response.Content
                .ReadFromJsonAsync<List<LRCLibDto>>(
                    cancellationToken: cancellationToken);

            return (results ?? [])
                .Select(x => MapLRCLibResult(x, query))
                .ToList();
        }

        private static LyricsSearchResult MapLRCLibResult(LRCLibDto result, LyricsSearchQuery query)
        {
            var lrc = LyricsFileConverter.ToLRC(result.LyricsFile);

            return new LyricsSearchResult(
                Provider: "LRCLIB",
                ProviderId: result.Id.ToString(),
                TrackName: result.TrackName,
                ArtistName: result.ArtistName,
                AlbumName: result.AlbumName,
                DurationSeconds: (int)Math.Round(result.Duration),
                SyncType: GetSyncType(result),
                PlainLyrics: result.PlainLyrics,
                SyncedLyrics: lrc ?? result.SyncedLyrics,
                RawLyricsFile: result.LyricsFile,
                MatchScore: CalculateMatchScore(result, query)
                );
        }

        private static double CalculateMatchScore(LRCLibDto result, LyricsSearchQuery query)
        {
            double score = 0;

            if (string.Equals(
                result.TrackName.Trim(),
                query.SongTitle.Trim(),
                StringComparison.OrdinalIgnoreCase))
            {
                score += 50;
            }

            if (!string.IsNullOrWhiteSpace(query.ArtistName) &&
                string.Equals(
                    result.ArtistName.Trim(),
                    query.ArtistName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                score += 35;
            }

            if (!string.IsNullOrWhiteSpace(query.AlbumName) &&
                string.Equals(
                    result.AlbumName.Trim(),
                    query.AlbumName.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                score += 10;
            }

            if (query.DurationSeconds.HasValue)
            {
                var difference = Math.Abs(
                    result.Duration - query.DurationSeconds.Value);

                score += difference <= 2 ? 5 : 0;
            }

            return score;
        }

        private static LyricsType GetSyncType(LRCLibDto result)
        {
            if (result.HasWordSync)
                return LyricsType.enhanced;

            if (!string.IsNullOrWhiteSpace(result.SyncedLyrics))
                return LyricsType.synced;

            if (!string.IsNullOrWhiteSpace(result.PlainLyrics))
                return LyricsType.plain;

            return LyricsType.plain;
        }
        private async Task<HttpResponseMessage> SendRequestAsync(
            HttpClient client,
            string endpoint,
            CancellationToken cancellationToken)
        {
            using var lease = await _rateLimiter.AcquireAsync(
                permitCount: 1,
                cancellationToken);

            if (!lease.IsAcquired)
                throw new HttpRequestException(
                    "LRCLIB rate limit exceeded. Try again shortly.");

            return await client.GetAsync(endpoint, cancellationToken);
        }

        public void Dispose()
        {
            _rateLimiter.Dispose();
        }
    }

    public sealed record LyricsSearchQuery(
        string SongTitle,
        string? ArtistName = null,
        string? AlbumName = null,
        int? DurationSeconds = null
        );

    public sealed record LyricsSearchResult(
        string Provider,
        string ProviderId,
        string TrackName,
        string ArtistName,
        string AlbumName,
        int DurationSeconds,
        LyricsType SyncType,
        string? PlainLyrics,
        string? SyncedLyrics,
        string? RawLyricsFile,
        double MatchScore
        );


    internal sealed class LRCLibDto
    {
        public int Id { get; set; }

        public string TrackName { get; set; } = "";
        public string ArtistName { get; set; } = "";
        public string AlbumName { get; set; } = "";

        public double Duration { get; set; }

        public bool Instrumental { get; set; }
        public bool HasWordSync { get; set; }

        public string? PlainLyrics { get; set; }
        public string? SyncedLyrics { get; set; }

        [JsonPropertyName("lyricsfile")]
        public string? LyricsFile { get; set; }
    }
}
