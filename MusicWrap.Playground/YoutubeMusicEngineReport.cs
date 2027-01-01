#:property TargetFramework=net11.0-windows
#:project ../MusicWrap.Core/MusicWrap.Core.csproj
#:package Microsoft.Extensions.Logging.Console@10.*

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.Core.Services.Contracts;
using System.Text;
using System.Diagnostics;

#region  Service Registration
var services = new ServiceCollection();

services.AddLogging(
builder =>
{
    builder.AddConsole();
    builder.SetMinimumLevel(LogLevel.Information);
}
);

services.AddHttpClient(YoutubeMusicEngine.YTMClientName, client =>
{
    client.BaseAddress = new Uri(WebRemix.ApiBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
    client.DefaultRequestHeaders.UserAgent.ParseAdd(WebRemix.UserAgent);
    client.DefaultRequestHeaders.Add("X-Goog-Api-Format-Version", "1");
    client.DefaultRequestHeaders.Add("X-YouTube-Client-Name", WebRemix.ClientId);
    client.DefaultRequestHeaders.Add("X-YouTube-Client-Version", WebRemix.ClientVersion);
    client.DefaultRequestHeaders.Add("X-Origin", WebRemix.Origin);
    client.DefaultRequestHeaders.Referrer = new Uri(WebRemix.Referer);
});
var serviceProvider = services.BuildServiceProvider();

#endregion

var engine = ActivatorUtilities.CreateInstance<YoutubeMusicEngine>(serviceProvider);

var tests = new Tests(engine, serviceProvider.GetRequiredService<ILogger<Tests>>());

if (args.Length > 0)
{
    var query = args[0];
    var filter = YoutubeMusicSearchFilter.Artist;
    if (args.Length > 1 && Enum.TryParse<YoutubeMusicSearchFilter>(args[1], true, out var parsedFilter))
    {
        filter = parsedFilter;
    }
    await tests.Run(query, filter);
    await tests.RunSummary(query);
    await tests.RunAll(query);
}
else
{
    await tests.Run();
    await tests.RunSummary();
    await tests.RunAll();
}

return 0;

#region Tests
class Tests(YoutubeMusicEngine engine, ILogger<Tests> logger)
{
    private readonly YoutubeMusicEngine _engine = engine;
    private readonly ILogger<Tests> _logger = logger;

    private const string _outputDir = "out";

    public async Task Run(string query = "Imagine Dragons Believer", YoutubeMusicSearchFilter filter = YoutubeMusicSearchFilter.Artist)
    {
        Console.WriteLine("Starting YoutubeMusicEngine tests...\nSearching for query: " + query + " with filter: " + filter);
        var searchResults = await _engine.SearchAsync(query, filter);
        Console.WriteLine($"Processing search results...");
        var results = SearchResultsToString(searchResults, query, filter);
        Console.WriteLine($"Writing report to {_outputDir}/YoutubeMusicSearchReport.html");
        WriteReport("YoutubeMusicSearchReport.html", results);
    }

    public async Task RunSummary(string query = "Imagine Dragons Believer")
    {
        Console.WriteLine("Starting YoutubeMusicEngine summary tests...\nSearching for query: " + query);
        var searchResults = await _engine.SearchSummaryAsync(query);
        Console.WriteLine($"Processing search results...");
        var results = SearchSummaryToString(searchResults, query);
        Console.WriteLine($"Writing report to {_outputDir}/YoutubeMusicSearchSummaryReport.html");
        WriteReport("YoutubeMusicSearchSummaryReport.html", results);
    }

    public async Task RunAll(string query = "Imagine Dragons Believer")
    {
        Console.WriteLine("Starting YoutubeMusicEngine all tests...\nSearching for query: " + query);
        var searchResults = await _engine.SearchAllAsync(query);
        Console.WriteLine($"Processing search results...");
        var results = SearchAllResultToString(searchResults, query);
        Console.WriteLine($"Writing report to {_outputDir}/YoutubeMusicSearchAllReport.html");
        WriteReport("YoutubeMusicSearchAllReport.html", results);
    }

    private string SearchAllResultToString(Result<YoutubeMusicSearchAllResult> searchResults, string query)
    {
        switch (searchResults)
        {
            case YoutubeMusicSearchAllResult result:
                var sb = new StringBuilder();
                sb.AppendLine("<h1>Search All Results</h1>");
                sb.AppendLine($"<p>Found {result.TopResults.Count} top results.</p>");
                if (!string.IsNullOrEmpty(query))
                    sb.AppendLine($"<p>Query: {query}</p>");

                sb.AppendLine("<h2>Top Results</h2>");
                sb.AppendLine("<ul style=\"list-style-type: none; padding: 0; display: flex; flex-direction: column; gap: 8px;\">");
                foreach (var item in result.TopResults)
                {
                    sb.AppendLine("<li style=\"display: flex; background-color: #f1f1f1f1; padding: 8px; border-radius: 8px;\">");
                    if (item.Thumbnail is not null)
                    {
                        sb.AppendLine($"<img src=\"{item.Thumbnail.Url}\" alt=\"{item.Title}\" height=\"120\"/>");
                    }
                    sb.AppendLine("<div style=\"margin-left: 16px; display: flex; flex-direction: column; justify-content: center;\">");
                    sb.AppendLine($"<strong>{item.Title}</strong> ({item.GetType().Name}) - {item.Id}");
                    sb.AppendLine($"<br/>Share Link: <a href=\"{item.ShareLink}\">{item.ShareLink}</a>");
                    sb.AppendLine("</div>");
                    sb.AppendLine("</li>");
                }
                sb.AppendLine("</ul>");

                sb.AppendLine("<h2>Sections</h2>");

                foreach (var item in result.Sections)
                {
                    sb.AppendLine($"<h2>Section: {item.Filter}</h2>");
                    sb.AppendLine($"<p>Found {item.Items.Count} items.</p>");
                    sb.AppendLine("<ul style=\"list-style-type: none; padding: 0; display: flex; flex-direction: column; gap: 8px;\">");
                    foreach (var sectionItem in item.Items)
                    {
                        sb.AppendLine("<li style=\"display: flex; background-color: #f1f1f1f1; padding: 8px; border-radius: 8px;\">");
                        if (sectionItem.Thumbnail is not null)
                        {
                            sb.AppendLine($"<img src=\"{sectionItem.Thumbnail.Url}\" alt=\"{sectionItem.Title}\" height=\"120\"/>");
                        }
                        sb.AppendLine("<div style=\"margin-left: 16px; display: flex; flex-direction: column; justify-content: center;\">");
                        sb.AppendLine($"<strong>{sectionItem.Title}</strong> ({sectionItem.GetType().Name}) - {sectionItem.Id}");
                        sb.AppendLine($"<br/>Share Link: <a href=\"{sectionItem.ShareLink}\">{sectionItem.ShareLink}</a>");
                        sb.AppendLine("</div>");
                        sb.AppendLine("</li>");
                    }
                    sb.AppendLine("</ul>");
                }

                return sb.ToString();
            case Exception ex:
                return $"<h1>Search all failed</h1><pre>{ex}</pre>";
            default:
                return "<h1>Unknown result type</h1>";
        }
    }

    private string SearchSummaryToString(Result<YoutubeMusicSearchSummary> searchResults, string query)
    {
        switch (searchResults)
        {
            case YoutubeMusicSearchSummary result:
                var grouped = result.Topresults.GroupBy(i => i.GetType().Name).ToList();
                var sb = new StringBuilder();
                sb.AppendLine("<h1>Search Summary</h1>");
                sb.AppendLine($"<p>Found {result.Topresults.Count} top items.</p>");
                if (!string.IsNullOrEmpty(query))
                    sb.AppendLine($"<p>Query: {query}</p>");

                sb.AppendLine("<ul style=\"list-style-type: none; padding: 0; display: flex; flex-direction: column; gap: 8px;\">");
                foreach (var group in grouped)
                {
                    sb.AppendLine($"<li><strong>{group.Key}</strong> ({group.Count()} items)</li>");
                    sb.AppendLine("<ul style=\"list-style-type: none; padding: 0; display: flex; flex-direction: column; gap: 8px;\">");
                    foreach (var item in group)
                    {
                        sb.AppendLine("<li style=\"display: flex; background-color: #f1f1f1f1; padding: 8px; border-radius: 8px;\">");
                        if (item.Thumbnail is not null)
                        {
                            sb.AppendLine($"<img src=\"{item.Thumbnail.Url}\" alt=\"{item.Title}\" height=\"120\"/>");
                        }
                        sb.AppendLine("<div style=\"margin-left: 16px; display: flex; flex-direction: column; justify-content: center;\">");
                        sb.AppendLine($"<strong>{item.Title}</strong> ({item.GetType().Name}) - {item.Id}");
                        sb.AppendLine($"<br/>Share Link: <a href=\"{item.ShareLink}\">{item.ShareLink}</a>");
                        sb.AppendLine("</div>");
                        sb.AppendLine("</li>");
                    }
                    sb.AppendLine("</ul>");
                }
                sb.AppendLine("</ul>");
                return sb.ToString();
            case Exception ex:
                return $"<h1>Search summary failed</h1><pre>{ex}</pre>";
            default:
                return "<h1>Unknown result type</h1>";
        }
    }

    private static string SearchResultsToString(Result<YoutubeMusicSearchResult> searchResults, string? query, YoutubeMusicSearchFilter? filter)
    {
        switch (searchResults)
        {
            case YoutubeMusicSearchResult result:
                var sb = new StringBuilder();
                sb.AppendLine("<h1>Search Results</h1>");
                sb.AppendLine($"<p>Found {result.Items.Count} items.</p>");
                if (!string.IsNullOrEmpty(query))
                    sb.AppendLine($"<p>Query: {query}</p>");

                if (filter.HasValue)
                    sb.AppendLine($"<p>Filter: {filter}</p>");

                sb.AppendLine("<ul style=\"list-style-type: none; padding: 0; display: flex; flex-direction: column; gap: 8px;\">");
                foreach (var item in result.Items)
                {
                    sb.AppendLine("<li style=\"display: flex; background-color: #f1f1f1f1; padding: 8px; border-radius: 8px;\">");
                    if (item.Thumbnail is not null)
                    {
                        sb.AppendLine($"<img src=\"{item.Thumbnail.Url}\" alt=\"{item.Title}\" height=\"120\"/>");
                    }
                    sb.AppendLine("<div style=\"margin-left: 16px; display: flex; flex-direction: column; justify-content: center;\">");
                    sb.AppendLine($"<strong>{item.Title}</strong> ({item.GetType().Name}) - {item.Id}");
                    sb.AppendLine($"<br/>Share Link: <a href=\"{item.ShareLink}\">{item.ShareLink}</a>");
                    sb.AppendLine("</div>");
                    sb.AppendLine("</li>");
                }
                sb.AppendLine("</ul>");
                return sb.ToString();
            case Exception ex:
                return $"<h1>Search failed</h1><pre>{ex}</pre>";
            default:
                return "<h1>Unknown result type</h1>";
        }
    }

    private static void WriteReport(string fileName, string content)
    {
        if (!Directory.Exists(_outputDir))
        {
            Directory.CreateDirectory(_outputDir);
        }

        var filePath = Path.Combine(_outputDir, fileName);
        File.WriteAllText(filePath, content);
    }
}
#endregion

#region  Models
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