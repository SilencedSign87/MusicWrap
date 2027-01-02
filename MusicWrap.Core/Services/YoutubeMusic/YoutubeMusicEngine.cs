using Microsoft.Extensions.Logging;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using System.Text;
using System.Text.Json;

namespace MusicWrap.Core.Services.YoutubeMusic;

public sealed class YoutubeMusicEngine
{
    public static readonly string YTMClientName = "YTMUSIC";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<YoutubeMusicEngine> _logger;

    private static readonly YoutubeMusicSearchFilter[] AllFilters =
    [
        YoutubeMusicSearchFilter.Song,
        YoutubeMusicSearchFilter.Video,
        YoutubeMusicSearchFilter.Album,
        YoutubeMusicSearchFilter.Artist,
        YoutubeMusicSearchFilter.Podcast,
        YoutubeMusicSearchFilter.CommunityPlaylist,
        YoutubeMusicSearchFilter.FeaturedPlaylist,
    ];

    public YoutubeMusicEngine(ILogger<YoutubeMusicEngine> logger, IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public async Task<Option<YoutubeMusicSearchResult>> SearchAsync(string query, YoutubeMusicSearchFilter filter, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        try
        {
            return new Some<YoutubeMusicSearchResult>(await FetchSearchResultAsync(query, filter, ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YouTube Music search failed (query={Query}, filter={Filter})", query, filter);
            return new None();
        }
    }

    public async Task<Option<YoutubeMusicSearchSummary>> SearchSummaryAsync(string query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        try
        {
            return new Some<YoutubeMusicSearchSummary>(await FetchSearchSummaryAsync(query, ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YouTube Music search summary failed (query={Query})", query);
            return new None();
        }
    }

    public async Task<Option<YoutubeMusicSearchAllResult>> SearchAllAsync(string query, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);

        try
        {
            var summaryTask = FetchSearchSummaryAsync(query, ct);
            var sectionTasks = AllFilters
                .Select(filter => FetchSearchResultAsync(query, filter, ct))
                .ToArray();

            await Task.WhenAll(sectionTasks.Cast<Task>().Append(summaryTask));

            var sections = new List<YoutubeMusicSearchSection>(sectionTasks.Length);
            for (var i = 0; i < sectionTasks.Length; i++)
            {
                var page = await sectionTasks[i];
                sections.Add(new YoutubeMusicSearchSection(AllFilters[i], page.Items, page.Continuation));
            }

            var summary = await summaryTask;
            return new Some<YoutubeMusicSearchAllResult>(new YoutubeMusicSearchAllResult(summary.Topresults, sections));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YouTube Music search-all failed (query={Query})", query);
            return new None();
        }
    }

    public async Task<Option<YoutubeMusicSearchResult>> ContinueSearchAsync(
       string continuation,
       CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(continuation);

        try
        {
            var response = await PostSearchAsync(
                new SearchRequestBody
                {
                    Context = SearchContext.CreateWebRemix(),
                    Query = null,
                    Params = null,
                },
                continuation,
                cancellationToken);

            return new Some<YoutubeMusicSearchResult>(YoutubeMusicSearchPage.ParseContinuation(response));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YouTube Music search continuation failed");
            return new None();
        }
    }

    public async Task<Option<YoutubeMusicAlbumResult>> GetAlbumAsync(string browseId, bool withSongs = true, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(browseId);

        try
        {
            return new Some<YoutubeMusicAlbumResult>(await FetchAlbumAsync(browseId, withSongs, ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "YouTube Music album failed (browseId={BrowseId})", browseId);
            return new None();
        }
    }

    public async Task<Option<YoutubeMusicPlaylistResult>> GetPlaylistAsync(string playlistId, CancellationToken ct = default)
    {
        try
        {
            var response = await PostBrowseAsync($"VL{playlistId}", browseParams: null, continuation: null, ct);
            return new Some<YoutubeMusicPlaylistResult>(
                YoutubeMusicPlaylistParser.ParsePlaylist(response, playlistId));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch YouTube Music playlist {PlaylistId}.", playlistId);
            return new None();
        }
    }
    public async Task<Option<YoutubeMusicPlaylistContinuationResult>> ContinuePlaylistAsync(string continuation, string? playlistId = null, CancellationToken ct = default)
    {
        try
        {
            var response = await PostBrowseAsync(browseId: null, browseParams: null, continuation, ct);
            return new Some<YoutubeMusicPlaylistContinuationResult>(
                YoutubeMusicPlaylistParser.ParseContinuation(response, playlistId));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to fetch continuation for YouTube Music playlist {PlaylistId}.",
                playlistId);
            return new None();
        }
    }

    #region Internal
    private async Task<YoutubeMusicSearchResult> FetchSearchResultAsync(
       string query, YoutubeMusicSearchFilter filter, CancellationToken ct)
    {
        var response = await PostSearchAsync(
            new SearchRequestBody
            {
                Context = SearchContext.CreateWebRemix(),
                Query = query,
                Params = filter.ToParam(),
            },
            continuation: null,
            ct);

        return YoutubeMusicSearchPage.ParseResult(response);
    }

    private async Task<YoutubeMusicSearchSummary> FetchSearchSummaryAsync(string query, CancellationToken ct)
    {
        var response = await PostSearchAsync(
            new SearchRequestBody
            {
                Context = SearchContext.CreateWebRemix(),
                Query = query,
            },
            continuation: null,
            ct);

        return YoutubeMusicSearchSummaryPage.Parse(response);
    }

    private async Task<YoutubeMusicSearchResponse> PostSearchAsync(SearchRequestBody body, string? continuation, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(YTMClientName);

        var uri = continuation is null
            ? "search?prettyPrint=false"
            : $"search?prettyPrint=false&continuation={Uri.EscapeDataString(continuation)}&ctoken={Uri.EscapeDataString(continuation)}";

        var payload = JsonSerializer.Serialize(body, YoutubeMusicJsonContext.Default.SearchRequestBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new StringContent(payload, encoding: Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);

        return await JsonSerializer.DeserializeAsync(
                   stream, YoutubeMusicJsonContext.Default.YoutubeMusicSearchResponse, ct)
               ?? throw new InvalidOperationException("YouTube Music returned an empty search response.");
    }

    private async Task<YoutubeMusicAlbumResult> FetchAlbumAsync(
       string browseId, bool withSongs, CancellationToken ct)
    {
        var response = await PostBrowseAsync(browseId, browseParams: null, continuation: null, ct);
        var album = YoutubeMusicAlbumParser.ParseAlbum(response, browseId);

        IReadOnlyList<Song> inlineSongs = withSongs
            ? YoutubeMusicAlbumParser.ParseSongs(response, album)
            : [];
        var otherVersions = YoutubeMusicAlbumParser.ParseOtherVersions(response);

        IReadOnlyList<Song> songs = [];
        if (withSongs)
        {
            try
            {
                var fetchedSongs = await FetchAlbumSongsAsync(album.PlaylistId, album, ct);
                songs = fetchedSongs.Count == 0 && inlineSongs.Count > 0 ? inlineSongs : fetchedSongs;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                if (inlineSongs.Count == 0) throw;
                songs = inlineSongs;
            }
        }

        return new YoutubeMusicAlbumResult(album, songs, otherVersions);
    }

    private async Task<List<Song>> FetchAlbumSongsAsync(
        string playlistId, Album album, CancellationToken ct)
    {
        static void AppendSongs(
            Dictionary<string, Song> songs,
            List<MusicResponsiveListItemRenderer> candidates,
            IReadOnlyList<Song> parsedSongs,
            string source,
            string playlist)
        {
            if (candidates.Count > 0 && parsedSongs.Count == 0)
                throw new InvalidOperationException(
                    $"Unable to parse album songs from {source} for playlist {playlist}.");

            foreach (var song in parsedSongs)
                songs.TryAdd(song.Id, song);
        }

        var response = await PostBrowseAsync($"VL{playlistId}", browseParams: null, continuation: null, ct);
        var songs = new Dictionary<string, Song>(StringComparer.Ordinal);
        AppendSongs(
            songs,
            YoutubeMusicAlbumParser.GetSongRenderers(response),
            YoutubeMusicAlbumParser.ParseSongs(response, album),
            "initial response",
            playlistId);

        var continuation = YoutubeMusicAlbumParser.GetSongContinuation(response);
        var seenContinuations = new HashSet<string>(StringComparer.Ordinal);
        var requestCount = 0;
        const int maxRequests = 50;
        var consecutiveEmptyResponses = 0;

        while (continuation is not null && requestCount < maxRequests)
        {
            if (!seenContinuations.Add(continuation)) break;
            requestCount++;

            response = await PostBrowseAsync(browseId: null, browseParams: null, continuation, ct);

            var candidates = YoutubeMusicAlbumParser.GetContinuationSongRenderers(response);
            var parsedSongs = YoutubeMusicAlbumParser.ParseContinuationSongs(response, album);

            var hasNewSongs = false;
            if (candidates.Count > 0 || parsedSongs.Count > 0)
            {
                var previousCount = songs.Count;
                AppendSongs(songs, candidates, parsedSongs, "continuation response", playlistId);
                hasNewSongs = songs.Count > previousCount;
            }

            if (!hasNewSongs)
            {
                consecutiveEmptyResponses++;
                if (consecutiveEmptyResponses >= 2) break;
            }
            else
            {
                consecutiveEmptyResponses = 0;
            }

            continuation = YoutubeMusicAlbumParser.GetNextSongContinuation(response);
        }

        return songs.Values.ToList();
    }

    private async Task<YoutubeMusicBrowseResponse> PostBrowseAsync(
       string? browseId, string? browseParams, string? continuation, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(YTMClientName);

        var body = new BrowseRequestBody
        {
            Context = SearchContext.CreateWebRemix(),
            BrowseId = browseId,
            Params = browseParams,
            Continuation = continuation,
        };

        var payload = JsonSerializer.Serialize(body, YoutubeMusicJsonContext.Default.BrowseRequestBody);

        using var request = new HttpRequestMessage(HttpMethod.Post, "browse?prettyPrint=false")
        {
            Content = new StringContent(payload, encoding: Encoding.UTF8, "application/json")
        };

        using var response = await client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(ct);

        return await JsonSerializer.DeserializeAsync(
                   stream, YoutubeMusicJsonContext.Default.YoutubeMusicBrowseResponse, ct)
               ?? throw new InvalidOperationException("YouTube Music returned an empty browse response.");
    }
    #endregion
}

#region Client
internal static class WebRemix
{
    public const string ClientName = "WEB_REMIX";
    public const string ClientVersion = "1.20260707.12.00";
    public const string ClientId = "67";
    public const string Origin = "https://music.youtube.com";
    public const string Referer = "https://music.youtube.com/";
    public const string ApiBaseUrl = "https://music.youtube.com/youtubei/v1/";
    public const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:140.0) Gecko/20100101 Firefox/140.0";


    public const string DefaultGl = "US";
    public const string DefaultHl = "en";
}
#endregion
