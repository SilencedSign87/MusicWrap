using System.Text.Json.Serialization;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

[JsonSourceGenerationOptions(
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false)]
[JsonSerializable(typeof(SearchRequestBody))]
[JsonSerializable(typeof(YoutubeMusicSearchResponse))]
[JsonSerializable(typeof(BrowseRequestBody))]
[JsonSerializable(typeof(YoutubeMusicBrowseResponse))]
internal partial class YoutubeMusicJsonContext : JsonSerializerContext;
