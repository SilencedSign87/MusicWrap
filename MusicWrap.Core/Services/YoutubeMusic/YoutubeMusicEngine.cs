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
