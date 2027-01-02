using System.Text.Json.Serialization;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

#region Root Post /youtubei/v1/browse
internal sealed record YoutubeMusicBrowseResponse
{
    [JsonPropertyName("contents")] public BrowseContents? Contents { get; init; }
    [JsonPropertyName("continuationContents")] public BrowseContinuationContents? ContinuationContents { get; init; }
    [JsonPropertyName("onResponseReceivedActions")]
    public List<BrowseResponseAction>? OnResponseReceivedActions { get; init; }
    [JsonPropertyName("header")] public BrowseHeader? Header { get; init; }
    [JsonPropertyName("microformat")] public Microformat? Microformat { get; init; }
    [JsonPropertyName("background")] public ThumbnailRenderer? Background { get; init; }
}

internal sealed record BrowseContents
{
    [JsonPropertyName("sectionListRenderer")] public SectionListRenderer? SectionListRenderer { get; init; }
    [JsonPropertyName("singleColumnBrowseResultsRenderer")]
    public BrowseTabs? SingleColumnBrowseResultsRenderer { get; init; }
    [JsonPropertyName("twoColumnBrowseResultsRenderer")]
    public TwoColumnBrowseResultsRenderer? TwoColumnBrowseResultsRenderer { get; init; }
}

internal sealed record BrowseTabs
{
    [JsonPropertyName("tabs")] public List<BrowseTab>? Tabs { get; init; }
}

internal sealed record BrowseTab
{
    [JsonPropertyName("tabRenderer")] public BrowseTabRenderer? TabRenderer { get; init; }
}

internal sealed record BrowseTabRenderer
{
    [JsonPropertyName("content")] public BrowseTabContent? Content { get; init; }
}

internal sealed record BrowseTabContent
{
    [JsonPropertyName("sectionListRenderer")] public SectionListRenderer? SectionListRenderer { get; init; }
}

internal sealed record TwoColumnBrowseResultsRenderer
{
    [JsonPropertyName("tabs")] public List<BrowseTab>? Tabs { get; init; }
    [JsonPropertyName("secondaryContents")] public BrowseSecondaryContents? SecondaryContents { get; init; }
}

internal sealed record BrowseSecondaryContents
{
    [JsonPropertyName("sectionListRenderer")] public SectionListRenderer? SectionListRenderer { get; init; }
}
#endregion
#region Continuations
internal sealed record BrowseContinuationContents
{
    [JsonPropertyName("sectionListContinuation")]
    public SectionListContinuation? SectionListContinuation { get; init; }
    [JsonPropertyName("musicPlaylistShelfContinuation")]
    public MusicPlaylistShelfContinuation? MusicPlaylistShelfContinuation { get; init; }
    [JsonPropertyName("musicShelfContinuation")] public MusicShelfRenderer? MusicShelfContinuation { get; init; }
}
internal sealed record SectionListContinuation
{
    [JsonPropertyName("contents")] public List<SectionListContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record MusicPlaylistShelfContinuation
{
    [JsonPropertyName("contents")] public List<MusicShelfContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record BrowseResponseAction
{
    [JsonPropertyName("appendContinuationItemsAction")]
    public AppendContinuationItemsAction? AppendContinuationItemsAction { get; init; }
}

internal sealed record AppendContinuationItemsAction
{
    [JsonPropertyName("continuationItems")] public List<MusicShelfContent>? ContinuationItems { get; init; }
}
#endregion

#region Headers and microformat
internal sealed record BrowseHeader
{
    [JsonPropertyName("musicDetailHeaderRenderer")] public MusicDetailHeaderRenderer? MusicDetailHeaderRenderer { get; init; }
    [JsonPropertyName("musicEditablePlaylistDetailHeaderRenderer")]
    public MusicEditablePlaylistDetailHeaderRenderer? MusicEditablePlaylistDetailHeaderRenderer { get; init; }
    [JsonPropertyName("musicVisualHeaderRenderer")] public MusicVisualHeaderRenderer? MusicVisualHeaderRenderer { get; init; }
    [JsonPropertyName("musicHeaderRenderer")] public MusicHeaderRenderer? MusicHeaderRenderer { get; init; }
}

internal sealed record MusicResponsiveHeaderRenderer
{
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
    [JsonPropertyName("buttons")] public List<MusicResponsiveHeaderButton>? Buttons { get; init; }
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("secondSubtitle")] public Runs? SecondSubtitle { get; init; }
    [JsonPropertyName("straplineTextOne")] public Runs? StraplineTextOne { get; init; }
}

internal sealed record MusicResponsiveHeaderButton
{
    [JsonPropertyName("musicPlayButtonRenderer")]
    public MusicPlayButtonRenderer? MusicPlayButtonRenderer { get; init; }
    [JsonPropertyName("menuRenderer")] public MenuRenderer? MenuRenderer { get; init; }
}

internal sealed record MusicEditablePlaylistDetailHeaderRenderer
{
    [JsonPropertyName("header")] public MusicEditablePlaylistDetailHeader? Header { get; init; }
}

internal sealed record MusicEditablePlaylistDetailHeader
{
    [JsonPropertyName("musicDetailHeaderRenderer")] public MusicDetailHeaderRenderer? MusicDetailHeaderRenderer { get; init; }
    [JsonPropertyName("musicResponsiveHeaderRenderer")]
    public MusicResponsiveHeaderRenderer? MusicResponsiveHeaderRenderer { get; init; }
}

internal sealed record MusicDetailHeaderRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("secondSubtitle")] public Runs? SecondSubtitle { get; init; }
    [JsonPropertyName("description")] public Runs? Description { get; init; }
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
    [JsonPropertyName("menu")] public Menu? Menu { get; init; }
}

internal sealed record MusicVisualHeaderRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("foregroundThumbnail")] public ThumbnailRenderer? ForegroundThumbnail { get; init; }
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
}

internal sealed record MusicHeaderRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("straplineTextOne")] public Runs? StraplineTextOne { get; init; }
}

internal sealed record Microformat
{
    [JsonPropertyName("microformatDataRenderer")] public MicroformatDataRenderer? MicroformatDataRenderer { get; init; }
}

internal sealed record MicroformatDataRenderer
{
    [JsonPropertyName("urlCanonical")] public string? UrlCanonical { get; init; }
}
#endregion

#region Shelves, carousel and two-row items
internal sealed record MusicPlaylistShelfRenderer
{
    [JsonPropertyName("playlistId")] public string? PlaylistId { get; init; }
    [JsonPropertyName("contents")] public List<MusicShelfContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record MusicCarouselShelfRenderer
{
    [JsonPropertyName("contents")] public List<MusicCarouselShelfContent>? Contents { get; init; }
}

internal sealed record MusicCarouselShelfContent
{
    [JsonPropertyName("musicTwoRowItemRenderer")] public MusicTwoRowItemRenderer? MusicTwoRowItemRenderer { get; init; }
}

internal sealed record MusicTwoRowItemRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("subtitleBadges")] public List<Badge>? SubtitleBadges { get; init; }
    [JsonPropertyName("menu")] public Menu? Menu { get; init; }
    [JsonPropertyName("thumbnailRenderer")] public ThumbnailRenderer? ThumbnailRenderer { get; init; }
    [JsonPropertyName("navigationEndpoint")] public NavigationEndpoint? NavigationEndpoint { get; init; }
    [JsonPropertyName("thumbnailOverlay")] public Overlay? ThumbnailOverlay { get; init; }

    public bool IsAlbum => NavigationEndpoint?.BrowseEndpoint?.IsAlbumEndpoint == true;
}
#endregion