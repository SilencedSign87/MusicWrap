using System.Text.Json.Serialization;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

internal sealed record SearchRequestBody
{
    [JsonPropertyName("context")] public required SearchContext Context { get; init; }
    [JsonPropertyName("query")] public string? Query { get; init; }
    [JsonPropertyName("params")] public string? Params { get; init; }
}

internal sealed record SearchContext
{
    [JsonPropertyName("client")] public required ClientInfo Client { get; init; }
    [JsonPropertyName("request")] public RequestInfo Request { get; init; } = new();
    [JsonPropertyName("user")] public UserInfo User { get; init; } = new();

    public static SearchContext CreateWebRemix() => new()
    {
        Client = new ClientInfo
        {
            ClientName = WebRemix.ClientName,
            ClientVersion = WebRemix.ClientVersion,
            Gl = WebRemix.DefaultGl,
            Hl = WebRemix.DefaultHl,
        },
    };

    internal sealed record ClientInfo
    {
        [JsonPropertyName("clientName")] public required string ClientName { get; init; }
        [JsonPropertyName("clientVersion")] public required string ClientVersion { get; init; }
        [JsonPropertyName("gl")] public required string Gl { get; init; }
        [JsonPropertyName("hl")] public required string Hl { get; init; }
    }

    internal sealed record RequestInfo
    {
        [JsonPropertyName("internalExperimentFlags")]
        public IReadOnlyList<string> InternalExperimentFlags { get; init; } = [];
        [JsonPropertyName("useSsl")] public bool UseSsl { get; init; } = true;
    }

    internal sealed record UserInfo
    {
        [JsonPropertyName("lockedSafetyMode")] public bool LockedSafetyMode { get; init; }
    }
}

internal sealed record BrowseRequestBody
{
    [JsonPropertyName("context")] public required SearchContext Context { get; init; }
    [JsonPropertyName("browseId")] public string? BrowseId { get; init; }
    [JsonPropertyName("params")] public string? Params { get; init; }
    [JsonPropertyName("continuation")] public string? Continuation { get; init; }
}
