using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

[JsonSourceGenerationOptions(
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = false)]
[JsonSerializable(typeof(SearchRequestBody))]
[JsonSerializable(typeof(YoutubeMusicSearchResponse))]
internal partial class YoutubeMusicJsonContext : JsonSerializerContext;
