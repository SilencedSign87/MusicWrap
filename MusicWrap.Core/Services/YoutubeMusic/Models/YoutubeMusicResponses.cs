using System.Text.Json.Serialization;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

/// Based on the implementation in https://github.com/rukamori/ArchiveTune and https://github.com/rukamori/core

#region Root Post /youtubei/v1/search
internal sealed record YoutubeMusicSearchResponse
{
    [JsonPropertyName("contents")] public SearchContents? Contents { get; init; }
    [JsonPropertyName("continuationContents")] public SearchContinuationContents? ContinuationContents { get; init; }
}

internal sealed record SearchContents
{
    [JsonPropertyName("tabbedSearchResultsRenderer")]
    public TabbedSearchResultsRenderer? TabbedSearchResultsRenderer { get; init; }
}

internal sealed record TabbedSearchResultsRenderer
{
    [JsonPropertyName("tabs")] public List<SearchTab>? Tabs { get; init; }
}

internal sealed record SearchTab
{
    [JsonPropertyName("tabRenderer")] public SearchTabRenderer? TabRenderer { get; init; }
}

internal sealed record SearchTabRenderer
{
    [JsonPropertyName("content")] public SearchTabContent? Content { get; init; }
}

internal sealed record SearchTabContent
{
    [JsonPropertyName("sectionListRenderer")] public SectionListRenderer? SectionListRenderer { get; init; }
}

internal sealed record SectionListRenderer
{
    [JsonPropertyName("contents")] public List<SectionListContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record SectionListContent
{
    [JsonPropertyName("musicShelfRenderer")] public MusicShelfRenderer? MusicShelfRenderer { get; init; }
    [JsonPropertyName("itemSectionRenderer")] public ItemSectionRenderer? ItemSectionRenderer { get; init; }
    [JsonPropertyName("musicCardShelfRenderer")] public MusicCardShelfRenderer? MusicCardShelfRenderer { get; init; }

    [JsonPropertyName("musicCarouselShelfRenderer")]
    public MusicCarouselShelfRenderer? MusicCarouselShelfRenderer { get; init; }
    [JsonPropertyName("musicPlaylistShelfRenderer")]
    public MusicPlaylistShelfRenderer? MusicPlaylistShelfRenderer { get; init; }
    [JsonPropertyName("musicResponsiveHeaderRenderer")]
    public MusicResponsiveHeaderRenderer? MusicResponsiveHeaderRenderer { get; init; }
    [JsonPropertyName("musicEditablePlaylistDetailHeaderRenderer")]
    public MusicEditablePlaylistDetailHeaderRenderer? MusicEditablePlaylistDetailHeaderRenderer { get; init; }
    [JsonPropertyName("musicDescriptionShelfRenderer")]
    public MusicDescriptionShelfRenderer? MusicDescriptionShelfRenderer { get; init; }
}

internal sealed record MusicDescriptionShelfRenderer
{
    [JsonPropertyName("description")] public Runs? Description { get; init; }
}

internal sealed record ItemSectionRenderer
{
    [JsonPropertyName("contents")] public List<ItemSectionContent>? Contents { get; init; }
}

internal sealed record ItemSectionContent
{
    [JsonPropertyName("musicShelfRenderer")] public MusicShelfRenderer? MusicShelfRenderer { get; init; }
    [JsonPropertyName("musicResponsiveListItemRenderer")]
    public MusicResponsiveListItemRenderer? MusicResponsiveListItemRenderer { get; init; }
}

internal sealed record MusicCardShelfRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
    [JsonPropertyName("header")] public MusicCardShelfHeader? Header { get; init; }
    [JsonPropertyName("contents")] public List<MusicCardShelfContent>? Contents { get; init; }
    [JsonPropertyName("buttons")] public List<Button>? Buttons { get; init; }
    [JsonPropertyName("onTap")] public NavigationEndpoint? OnTap { get; init; }
    [JsonPropertyName("subtitleBadges")] public List<Badge>? SubtitleBadges { get; init; }
}

internal sealed record MusicCardShelfHeader
{
    [JsonPropertyName("musicCardShelfHeaderBasicRenderer")]
    public MusicCardShelfHeaderBasicRenderer? MusicCardShelfHeaderBasicRenderer { get; init; }
}

internal sealed record MusicCardShelfHeaderBasicRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
}

internal sealed record MusicCardShelfContent
{
    [JsonPropertyName("musicResponsiveListItemRenderer")]
    public MusicResponsiveListItemRenderer? MusicResponsiveListItemRenderer { get; init; }
}

internal sealed record Button
{
    [JsonPropertyName("buttonRenderer")] public ButtonRenderer? ButtonRenderer { get; init; }
}

internal sealed record ButtonRenderer
{
    [JsonPropertyName("icon")] public Icon? Icon { get; init; }
    [JsonPropertyName("command")] public NavigationEndpoint? Command { get; init; }
}

internal sealed record MusicShelfRenderer
{
    [JsonPropertyName("contents")] public List<MusicShelfContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record MusicShelfContent
{
    [JsonPropertyName("musicResponsiveListItemRenderer")]
    public MusicResponsiveListItemRenderer? MusicResponsiveListItemRenderer { get; init; }
    [JsonPropertyName("musicMultiRowListItemRenderer")]
    public MusicMultiRowListItemRenderer? MusicMultiRowListItemRenderer { get; init; }
    [JsonPropertyName("continuationItemRenderer")]
    public ContinuationItemRenderer? ContinuationItemRenderer { get; init; }
}

internal sealed record MusicMultiRowListItemRenderer
{
    [JsonPropertyName("title")] public Runs? Title { get; init; }
    [JsonPropertyName("subtitle")] public Runs? Subtitle { get; init; }
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
    [JsonPropertyName("onTap")] public NavigationEndpoint? OnTap { get; init; }
    [JsonPropertyName("overlay")] public Overlay? Overlay { get; init; }
}

#endregion

#region continuation
internal sealed record SearchContinuationContents
{
    [JsonPropertyName("musicShelfContinuation")]
    public MusicShelfContinuation? MusicShelfContinuation { get; init; }
}

internal sealed record MusicShelfContinuation
{
    [JsonPropertyName("contents")] public List<MusicShelfContent>? Contents { get; init; }
    [JsonPropertyName("continuations")] public List<Continuation>? Continuations { get; init; }
}

internal sealed record Continuation
{
    [JsonPropertyName("nextContinuationData")] public NextContinuationData? NextContinuationData { get; init; }

    [JsonPropertyName("nextRadioContinuationData")]
    public NextContinuationData? NextRadioContinuationData { get; init; }
}

internal sealed record NextContinuationData
{
    [JsonPropertyName("continuation")] public string? Token { get; init; }
}

internal sealed record ContinuationItemRenderer
{
    [JsonPropertyName("continuationEndpoint")] public ContinuationEndpoint? ContinuationEndpoint { get; init; }
}

internal sealed record ContinuationEndpoint
{
    [JsonPropertyName("continuationCommand")] public ContinuationCommand? ContinuationCommand { get; init; }
}

internal sealed record ContinuationCommand
{
    [JsonPropertyName("token")] public string? Token { get; init; }
}

internal static class ContinuationListExtensions
{
    public static string? GetContinuation(this List<Continuation>? continuations) =>
        continuations?.FirstOrDefault()?.NextContinuationData?.Token
        ?? continuations?.FirstOrDefault()?.NextRadioContinuationData?.Token;

    public static string? GetContinuation(this List<MusicShelfContent>? contents) =>
        contents?
            .FirstOrDefault(content => content.ContinuationItemRenderer is not null)?
            .ContinuationItemRenderer?.ContinuationEndpoint?.ContinuationCommand?.Token;
}

#endregion
#region List Item Renderer
internal sealed record MusicResponsiveListItemRenderer
{
    [JsonPropertyName("badges")] public List<Badge>? Badges { get; init; }
    [JsonPropertyName("flexColumns")] public List<FlexColumn>? FlexColumns { get; init; }
    [JsonPropertyName("thumbnail")] public ThumbnailRenderer? Thumbnail { get; init; }
    [JsonPropertyName("menu")] public Menu? Menu { get; init; }
    [JsonPropertyName("playlistItemData")] public PlaylistItemData? PlaylistItemData { get; init; }
    [JsonPropertyName("overlay")] public Overlay? Overlay { get; init; }
    [JsonPropertyName("navigationEndpoint")] public NavigationEndpoint? NavigationEndpoint { get; init; }
    [JsonPropertyName("fixedColumns")] public List<FlexColumn>? FixedColumns { get; init; }

    public WatchEndpoint? ResolvedWatchEndpoint =>
        NavigationEndpoint?.AnyWatchEndpoint
        ?? Overlay?.MusicItemThumbnailOverlayRenderer?.Content?.MusicPlayButtonRenderer
            ?.PlayNavigationEndpoint?.AnyWatchEndpoint;

    public bool IsEpisode =>
        ResolvedWatchEndpoint?.IsPodcastEpisodeEndpoint == true
        || NavigationEndpoint?.BrowseEndpoint?.IsPodcastEpisodeEndpoint == true
        || (FlexColumns?.Any(column =>
                column.Renderer?.Text?.Items?.Any(run =>
                    run.NavigationEndpoint?.BrowseEndpoint?.IsPodcastEpisodeEndpoint == true) == true) == true);

    public bool IsPodcast =>
        NavigationEndpoint?.BrowseEndpoint?.IsPodcastShowEndpoint == true;

    public bool IsSong =>
        !IsEpisode
        && (NavigationEndpoint is null
            || NavigationEndpoint.WatchEndpoint is not null
            || NavigationEndpoint.WatchPlaylistEndpoint is not null);

    private string? PageType => NavigationEndpoint?.BrowseEndpoint?.PageType;

    public bool IsPlaylist => PageType == MusicPageType.Playlist;

    public bool IsAlbum => PageType is MusicPageType.Album or MusicPageType.Audiobook;

    public bool IsArtist => PageType is MusicPageType.Artist or MusicPageType.LibraryArtist;
}

internal sealed record FlexColumn
{
    [JsonPropertyName("musicResponsiveListItemFlexColumnRenderer")]
    public FlexColumnRenderer? MusicResponsiveListItemFlexColumnRenderer { get; init; }

    [JsonPropertyName("musicResponsiveListItemFixedColumnRenderer")]
    public FlexColumnRenderer? MusicResponsiveListItemFixedColumnRenderer { get; init; }

    public FlexColumnRenderer? Renderer =>
        MusicResponsiveListItemFlexColumnRenderer ?? MusicResponsiveListItemFixedColumnRenderer;
}

internal sealed record FlexColumnRenderer
{
    [JsonPropertyName("text")] public Runs? Text { get; init; }
}

internal sealed record Badge
{
    [JsonPropertyName("musicInlineBadgeRenderer")] public MusicInlineBadgeRenderer? MusicInlineBadgeRenderer { get; init; }
}

internal sealed record MusicInlineBadgeRenderer
{
    [JsonPropertyName("icon")] public Icon? Icon { get; init; }
}

internal sealed record Icon
{
    [JsonPropertyName("iconType")] public string? IconType { get; init; }
}

internal sealed record PlaylistItemData
{
    [JsonPropertyName("videoId")] public string? VideoId { get; init; }
    [JsonPropertyName("playlistSetVideoId")] public string? PlaylistSetVideoId { get; init; }
}

internal sealed record Overlay
{
    [JsonPropertyName("musicItemThumbnailOverlayRenderer")]
    public MusicItemThumbnailOverlayRenderer? MusicItemThumbnailOverlayRenderer { get; init; }
}

internal sealed record MusicItemThumbnailOverlayRenderer
{
    [JsonPropertyName("content")] public OverlayContent? Content { get; init; }
}

internal sealed record OverlayContent
{
    [JsonPropertyName("musicPlayButtonRenderer")] public MusicPlayButtonRenderer? MusicPlayButtonRenderer { get; init; }
}

internal sealed record MusicPlayButtonRenderer
{
    [JsonPropertyName("playNavigationEndpoint")] public NavigationEndpoint? PlayNavigationEndpoint { get; init; }
}

internal sealed record Menu
{
    [JsonPropertyName("menuRenderer")] public MenuRenderer? MenuRenderer { get; init; }
}

internal sealed record MenuRenderer
{
    [JsonPropertyName("items")] public List<MenuRendererItem>? Items { get; init; }
    [JsonPropertyName("topLevelButtons")] public List<MenuTopLevelButton>? TopLevelButtons { get; init; }
}
internal sealed record MenuTopLevelButton
{
    [JsonPropertyName("buttonRenderer")] public MenuTopLevelButtonRenderer? ButtonRenderer { get; init; }
}
internal sealed record MenuTopLevelButtonRenderer
{
    [JsonPropertyName("navigationEndpoint")] public NavigationEndpoint? NavigationEndpoint { get; init; }
}

internal sealed record MenuRendererItem
{
    [JsonPropertyName("menuNavigationItemRenderer")]
    public MenuNavigationItemRenderer? MenuNavigationItemRenderer { get; init; }
}

internal sealed record MenuNavigationItemRenderer
{
    [JsonPropertyName("navigationEndpoint")] public NavigationEndpoint? NavigationEndpoint { get; init; }
}
#endregion

#region Text
internal sealed record Runs
{
    [JsonPropertyName("runs")] public List<Run>? Items { get; init; }
}

internal sealed record Run
{
    [JsonPropertyName("text")] public string? Text { get; init; }
    [JsonPropertyName("navigationEndpoint")] public NavigationEndpoint? NavigationEndpoint { get; init; }
}
#endregion

#region Endpoints
internal sealed record NavigationEndpoint
{
    [JsonPropertyName("watchEndpoint")] public WatchEndpoint? WatchEndpoint { get; init; }
    [JsonPropertyName("watchPlaylistEndpoint")] public WatchEndpoint? WatchPlaylistEndpoint { get; init; }
    [JsonPropertyName("browseEndpoint")] public BrowseEndpoint? BrowseEndpoint { get; init; }

    public WatchEndpoint? AnyWatchEndpoint => WatchEndpoint ?? WatchPlaylistEndpoint;
}

internal sealed record WatchEndpoint
{
    [JsonPropertyName("videoId")] public string? VideoId { get; init; }
    [JsonPropertyName("playlistId")] public string? PlaylistId { get; init; }
    [JsonPropertyName("playlistSetVideoId")] public string? PlaylistSetVideoId { get; init; }
    [JsonPropertyName("index")] public int? Index { get; init; }

    [JsonPropertyName("watchEndpointMusicSupportedConfigs")]
    public WatchEndpointMusicSupportedConfigs? WatchEndpointMusicSupportedConfigs { get; init; }

    public bool IsPodcastEpisodeEndpoint =>
        WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType
        == MusicVideoType.PodcastEpisode;
}

internal sealed record WatchEndpointMusicSupportedConfigs
{
    [JsonPropertyName("watchEndpointMusicConfig")]
    public WatchEndpointMusicConfig? WatchEndpointMusicConfig { get; init; }
}

internal sealed record WatchEndpointMusicConfig
{
    [JsonPropertyName("musicVideoType")] public string? MusicVideoType { get; init; }
}

internal sealed record BrowseEndpoint
{
    [JsonPropertyName("browseId")] public string? BrowseId { get; init; }
    [JsonPropertyName("browseEndpointContextSupportedConfigs")]
    public BrowseEndpointContextSupportedConfigs? BrowseEndpointContextSupportedConfigs { get; init; }

    public string? PageType =>
        BrowseEndpointContextSupportedConfigs?.BrowseEndpointContextMusicConfig?.PageType;

    public bool IsPodcastShowEndpoint =>
        BrowseId?.StartsWith(PodcastBrowseId.ShowPrefix, StringComparison.Ordinal) == true;

    public bool IsPodcastEpisodeEndpoint =>
        BrowseId?.StartsWith(PodcastBrowseId.EpisodePrefix, StringComparison.Ordinal) == true;

    public bool IsArtistEndpoint => PageType == MusicPageType.Artist;
    public bool IsAlbumEndpoint => PageType is MusicPageType.Album or MusicPageType.Audiobook;
    public bool IsPlaylistEndpoint => PageType == MusicPageType.Playlist;
}

internal sealed record BrowseEndpointContextSupportedConfigs
{
    [JsonPropertyName("browseEndpointContextMusicConfig")]
    public BrowseEndpointContextMusicConfig? BrowseEndpointContextMusicConfig { get; init; }
}

internal sealed record BrowseEndpointContextMusicConfig
{
    [JsonPropertyName("pageType")] public string? PageType { get; init; }
}
#endregion
#region Thumbnails
internal sealed record ThumbnailRenderer
{
    [JsonPropertyName("musicThumbnailRenderer")] public MusicThumbnailRenderer? MusicThumbnailRenderer { get; init; }
    [JsonPropertyName("croppedSquareThumbnailRenderer")]
    public MusicThumbnailRenderer? CroppedSquareThumbnailRenderer { get; init; }
    [JsonPropertyName("musicAnimatedThumbnailRenderer")]
    public MusicAnimatedThumbnailRenderer? MusicAnimatedThumbnailRenderer { get; init; }

    public Thumbnail? GetBestThumbnail() =>
        (MusicThumbnailRenderer ?? MusicAnimatedThumbnailRenderer?.BackupRenderer ?? CroppedSquareThumbnailRenderer)
        ?.GetBestThumbnail();
}

internal sealed record MusicAnimatedThumbnailRenderer
{
    [JsonPropertyName("backupRenderer")] public MusicThumbnailRenderer? BackupRenderer { get; init; }
}

internal sealed record MusicThumbnailRenderer
{
    [JsonPropertyName("thumbnail")] public Thumbnails? Thumbnail { get; init; }


    public Thumbnail? GetBestThumbnail()
    {
        var images = Thumbnail?.Items;
        if (images is null || images.Count == 0) return null;

        ThumbnailImage? best = null;
        var bestArea = 0L;
        foreach (var image in images)
        {
            if (string.IsNullOrWhiteSpace(image.Url)) continue;
            var width = image.Width ?? 0;
            var height = image.Height ?? 0;
            if (width <= 0 || height <= 0) continue;

            var area = (long)width * height;
            if (best is null || area > bestArea)
            {
                best = image;
                bestArea = area;
            }
        }

        best ??= images.LastOrDefault(image => !string.IsNullOrWhiteSpace(image.Url));
        if (best?.Url is null) return null;

        var url = best.Url.StartsWith("//", StringComparison.Ordinal)
            ? $"https:{best.Url}"
            : best.Url;
        return new Thumbnail(url, best.Width, best.Height);
    }
}

internal sealed record Thumbnails
{
    [JsonPropertyName("thumbnails")] public List<ThumbnailImage>? Items { get; init; }
}

internal sealed record ThumbnailImage
{
    [JsonPropertyName("url")] public string? Url { get; init; }
    [JsonPropertyName("width")] public int? Width { get; init; }
    [JsonPropertyName("height")] public int? Height { get; init; }
}

#endregion

#region Classification constants
internal static class MusicPageType
{
    public const string Album = "MUSIC_PAGE_TYPE_ALBUM";
    public const string Audiobook = "MUSIC_PAGE_TYPE_AUDIOBOOK";
    public const string Playlist = "MUSIC_PAGE_TYPE_PLAYLIST";
    public const string Artist = "MUSIC_PAGE_TYPE_ARTIST";
    public const string LibraryArtist = "MUSIC_PAGE_TYPE_LIBRARY_ARTIST";
}

internal static class MusicVideoType
{
    public const string Atv = "MUSIC_VIDEO_TYPE_ATV";
    public const string Omv = "MUSIC_VIDEO_TYPE_OMV";
    public const string Ugc = "MUSIC_VIDEO_TYPE_UGC";
    public const string PodcastEpisode = "MUSIC_VIDEO_TYPE_PODCAST_EPISODE";
}

internal static class PodcastBrowseId
{
    public const string ShowPrefix = "MPSP";
    public const string EpisodePrefix = "MPED";
}


#endregion}