namespace MusicWrap.Core.Services.YoutubeMusic.Models;

internal static class YoutubeMusicAlbumParser
{
    public static Album ParseAlbum(YoutubeMusicBrowseResponse response, string browseId)
    {
        var playlistId = GetPlaylistId(response)
            ?? throw new InvalidOperationException($"Missing album playlist id for {browseId}.");
        var title = GetTitle(response)
            ?? throw new InvalidOperationException($"Missing album title for {browseId}.");
        var thumbnail = GetThumbnail(response)
            ?? throw new InvalidOperationException($"Missing album thumbnail for {browseId}.");

        var artists = GetArtists(response);

        return new Album
        {
            Id = browseId,
            Title = title,
            Thumbnail = thumbnail,
            PlaylistId = playlistId,
            Artists = artists.Count > 0 ? artists : null,
            Year = GetYear(response),
            // Kotlin hardcodes false (explicit badge is not read from the album header yet).
            Explicit = false,
        };
    }

    public static List<Song> ParseSongs(YoutubeMusicBrowseResponse response, Album album) =>
        GetSongRenderers(response)
            .Select(renderer => ParseSong(renderer, album))
            .OfType<Song>()
            .ToList();

    public static List<Song> ParseContinuationSongs(YoutubeMusicBrowseResponse response, Album album) =>
        GetContinuationSongRenderers(response)
            .Select(renderer => ParseSong(renderer, album))
            .OfType<Song>()
            .ToList();

    public static IReadOnlyList<Album> ParseOtherVersions(YoutubeMusicBrowseResponse response)
    {
        var sections = response.Contents?
            .TwoColumnBrowseResultsRenderer?
            .SecondaryContents?
            .SectionListRenderer?
            .Contents;
        if (sections is null) return [];

        return sections
            .Select(section => section.MusicCarouselShelfRenderer)
            .OfType<MusicCarouselShelfRenderer>()
            .SelectMany(carousel => carousel.Contents ?? Enumerable.Empty<MusicCarouselShelfContent>())
            .Select(content => content.MusicTwoRowItemRenderer)
            .OfType<MusicTwoRowItemRenderer>()
            .Select(FromMusicTwoRowItemRenderer)
            .OfType<Album>()
            .DistinctBy(album => album.Id)
            .ToList();
    }

    public static List<MusicResponsiveListItemRenderer> GetSongRenderers(YoutubeMusicBrowseResponse response)
    {
        foreach (var section in GetSectionContents(response))
        {
            if (section.MusicShelfRenderer?.Contents is { } shelfContents)
            {
                var items = GetItems(shelfContents);
                if (HasTrackCandidates(items)) return items;
            }

            if (section.MusicPlaylistShelfRenderer?.Contents is { } playlistContents)
            {
                var items = GetItems(playlistContents);
                if (HasTrackCandidates(items)) return items;
            }

            if (section.ItemSectionRenderer?.Contents is { } itemContents)
            {
                foreach (var content in itemContents)
                {
                    if (content.MusicShelfRenderer?.Contents is not { } nestedContents) continue;
                    var items = GetItems(nestedContents);
                    if (HasTrackCandidates(items)) return items;
                }
            }
        }

        return [];
    }

    public static string? GetSongContinuation(YoutubeMusicBrowseResponse response)
    {
        foreach (var section in GetSectionContents(response))
        {
            if (section.MusicShelfRenderer is { } shelf
                && HasTrackCandidates(GetItems(shelf.Contents)))
            {
                var continuation = shelf.Contents.GetContinuation()
                    ?? shelf.Continuations.GetContinuation();
                if (continuation is not null) return continuation;
            }

            if (section.MusicPlaylistShelfRenderer is { } playlistShelf
                && HasTrackCandidates(GetItems(playlistShelf.Contents)))
            {
                var continuation = playlistShelf.Contents.GetContinuation()
                    ?? playlistShelf.Continuations.GetContinuation();
                if (continuation is not null) return continuation;
            }

            if (section.ItemSectionRenderer?.Contents is { } itemContents)
            {
                foreach (var content in itemContents)
                {
                    if (content.MusicShelfRenderer is not { } nestedShelf
                        || !HasTrackCandidates(GetItems(nestedShelf.Contents)))
                        continue;

                    var continuation = nestedShelf.Contents.GetContinuation()
                        ?? nestedShelf.Continuations.GetContinuation();
                    if (continuation is not null) return continuation;
                }
            }
        }

        return null;
    }

    public static List<MusicResponsiveListItemRenderer> GetContinuationSongRenderers(YoutubeMusicBrowseResponse response)
    {
        var appendedItems = GetItems(
            (response.OnResponseReceivedActions ?? Enumerable.Empty<BrowseResponseAction>())
                .SelectMany(action => action.AppendContinuationItemsAction?.ContinuationItems
                    ?? Enumerable.Empty<MusicShelfContent>())
                .ToList());
        if (HasTrackCandidates(appendedItems)) return appendedItems;

        var playlistShelfItems = GetItems(response.ContinuationContents?
            .MusicPlaylistShelfContinuation?.Contents);
        if (HasTrackCandidates(playlistShelfItems)) return playlistShelfItems;

        var shelfItems = GetItems(response.ContinuationContents?
            .MusicShelfContinuation?.Contents);
        if (HasTrackCandidates(shelfItems)) return shelfItems;

        return [];
    }

    public static string? GetNextSongContinuation(YoutubeMusicBrowseResponse response)
    {
        var appended = (response.OnResponseReceivedActions ?? Enumerable.Empty<BrowseResponseAction>())
            .SelectMany(action => action.AppendContinuationItemsAction?.ContinuationItems
                ?? Enumerable.Empty<MusicShelfContent>())
            .ToList();
        if (appended.GetContinuation() is { } appendedContinuation) return appendedContinuation;

        var playlistShelf = response.ContinuationContents?.MusicPlaylistShelfContinuation;
        if (playlistShelf?.Contents.GetContinuation() is { } playlistContentsContinuation)
            return playlistContentsContinuation;
        if (playlistShelf?.Continuations.GetContinuation() is { } playlistContinuation)
            return playlistContinuation;

        var shelf = response.ContinuationContents?.MusicShelfContinuation;
        if (shelf?.Contents.GetContinuation() is { } shelfContentsContinuation)
            return shelfContentsContinuation;
        if (shelf?.Continuations.GetContinuation() is { } shelfContinuation)
            return shelfContinuation;

        return null;
    }

    #region Internal
    private static Song? ParseSong(MusicResponsiveListItemRenderer renderer, Album? album)
    {
        var title = renderer.FlexColumns?
            .FirstOrDefault()?.Renderer?.Text?.Items?.FirstOrDefault()?.Text
            ?? YoutubeMusicSearchPage.ExtractRuns(renderer.FlexColumns, "MUSIC_VIDEO")
                .FirstOrDefault()?.Text;
        if (title is null) return null;

        var duration = FindDuration(renderer);

        var overlayEndpoint = renderer.Overlay?
            .MusicItemThumbnailOverlayRenderer?.Content?.MusicPlayButtonRenderer?
            .PlayNavigationEndpoint?.WatchEndpoint;
        var navigationEndpoint = renderer.NavigationEndpoint?.WatchEndpoint;
        var watchEndpoint = overlayEndpoint ?? navigationEndpoint;

        var videoId = renderer.PlaylistItemData?.VideoId
            ?? overlayEndpoint?.VideoId
            ?? navigationEndpoint?.VideoId;
        if (videoId is null) return null;

        var thumbnail = renderer.Thumbnail?.GetBestThumbnail() ?? album?.Thumbnail;
        if (thumbnail is null) return null;

        AlbumRef? songAlbum = null;
        if (album is not null)
        {
            songAlbum = new AlbumRef(album.Title, album.Id);
        }
        else if (FindAlbumRun(renderer) is { } albumRun
                 && albumRun.NavigationEndpoint?.BrowseEndpoint?.BrowseId is { } albumBrowseId)
        {
            songAlbum = new AlbumRef(albumRun.Text ?? string.Empty, albumBrowseId);
        }

        var artists = YoutubeMusicSearchPage
            .ExtractRuns(renderer.FlexColumns, MusicPageType.Artist)
            .Select(run => new ArtistRef(
                run.Text ?? string.Empty,
                run.NavigationEndpoint?.BrowseEndpoint?.BrowseId))
            .ToList();
        if (artists.Count == 0)
            artists = album?.Artists?.ToList() ?? [];

        return new Song
        {
            Id = videoId,
            Title = title,
            Thumbnail = thumbnail,
            Explicit = YoutubeMusicSearchPage.IsExplicit(renderer.Badges),
            Artists = artists,
            Album = songAlbum,
            DurationSeconds = duration,
            VideoType = YoutubeMusicSearchPage.ToVideoType(
                watchEndpoint?.WatchEndpointMusicSupportedConfigs?
                    .WatchEndpointMusicConfig?.MusicVideoType),
        };
    }

    private static Album? FromMusicTwoRowItemRenderer(MusicTwoRowItemRenderer renderer)
    {
        if (!renderer.IsAlbum) return null;

        var thumbnail = renderer.ThumbnailRenderer?.GetBestThumbnail();
        if (thumbnail is null) return null;

        var subtitleRuns = renderer.Subtitle?.Items;
        if (subtitleRuns is null) return null;
        var subtitleGroups = YoutubeMusicSearchPage.SplitBySeparator(subtitleRuns);

        var browseId = renderer.NavigationEndpoint?.BrowseEndpoint?.BrowseId;
        if (browseId is null) return null;

        var playlistId = renderer.ThumbnailOverlay?
            .MusicItemThumbnailOverlayRenderer?.Content?.MusicPlayButtonRenderer?
            .PlayNavigationEndpoint?.WatchPlaylistEndpoint?.PlaylistId;
        if (playlistId is null) return null;

        var title = renderer.Title?.Items?.FirstOrDefault()?.Text;
        if (title is null) return null;

        var artistGroup = subtitleGroups.ElementAtOrDefault(1);
        if (artistGroup is null) return null;

        return new Album
        {
            Id = browseId,
            Title = title,
            Thumbnail = thumbnail,
            PlaylistId = playlistId,
            Artists = YoutubeMusicSearchPage.ToOddArtists(artistGroup),
            Year = YoutubeMusicSearchPage.TryParseStrictInt(subtitleRuns.LastOrDefault()?.Text),
            ReleaseType = YoutubeMusicAlbumReleaseTypes.FromLabel(
                subtitleGroups.FirstOrDefault() is { } labelGroup
                    ? string.Concat(labelGroup.Select(run => run.Text))
                    : null),
            Explicit = YoutubeMusicSearchPage.IsExplicit(renderer.SubtitleBadges),
        };
    }

    private static string? GetPlaylistId(YoutubeMusicBrowseResponse response)
    {
        if (response.Microformat?.MicroformatDataRenderer?.UrlCanonical is { } canonical
            && canonical.IndexOf("list=", StringComparison.Ordinal) is var marker and >= 0)
        {
            var value = canonical[(marker + "list=".Length)..];
            var end = value.IndexOf('&');
            if (end >= 0) value = value[..end];
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }

        if (GetHeader(response)?.Buttons is { } headerButtons)
        {
            foreach (var button in headerButtons)
            {
                var playlistId = button.MusicPlayButtonRenderer?.PlayNavigationEndpoint?
                    .AnyWatchEndpoint?.PlaylistId;
                if (playlistId is not null) return playlistId;
            }
        }

        if (response.Header?.MusicDetailHeaderRenderer?.Menu?.MenuRenderer?.TopLevelButtons
            is { } topLevelButtons)
        {
            foreach (var button in topLevelButtons)
            {
                var playlistId = button.ButtonRenderer?.NavigationEndpoint?.AnyWatchEndpoint?.PlaylistId;
                if (playlistId is not null) return playlistId;
            }
        }

        return null;
    }

    private static string? GetTitle(YoutubeMusicBrowseResponse response)
    {
        var title = GetHeader(response)?.Title
            ?? response.Header?.MusicDetailHeaderRenderer?.Title
            ?? response.Header?.MusicHeaderRenderer?.Title;
        return title?.Items?.FirstOrDefault()?.Text;
    }

    private static int? GetYear(YoutubeMusicBrowseResponse response)
    {
        var subtitle = GetHeader(response)?.Subtitle
            ?? response.Header?.MusicDetailHeaderRenderer?.Subtitle
            ?? response.Header?.MusicHeaderRenderer?.Subtitle;
        return YoutubeMusicSearchPage.TryParseStrictInt(subtitle?.Items?.LastOrDefault()?.Text);
    }

    private static Thumbnail? GetThumbnail(YoutubeMusicBrowseResponse response) =>
        response.Background?.GetBestThumbnail()
        ?? GetHeader(response)?.Thumbnail?.GetBestThumbnail()
        ?? response.Header?.MusicDetailHeaderRenderer?.Thumbnail?.GetBestThumbnail()
        ?? response.Header?.MusicVisualHeaderRenderer?.ForegroundThumbnail?.GetBestThumbnail()
        ?? response.Header?.MusicVisualHeaderRenderer?.Thumbnail?.GetBestThumbnail();

    private static List<ArtistRef> GetArtists(YoutubeMusicBrowseResponse response)
    {
        if (GetHeader(response)?.StraplineTextOne?.Items is { } straplineRuns)
            return YoutubeMusicSearchPage.ToOddArtists(straplineRuns);

        if (response.Header?.MusicDetailHeaderRenderer?.Subtitle?.Items is { } detailSubtitleRuns
            && YoutubeMusicSearchPage.SplitBySeparator(detailSubtitleRuns).ElementAtOrDefault(1) is { } group)
            return YoutubeMusicSearchPage.ToOddArtists(group);

        if (response.Header?.MusicHeaderRenderer?.StraplineTextOne?.Items is { } headerStraplineRuns)
            return YoutubeMusicSearchPage.ToOddArtists(headerStraplineRuns);

        return [];
    }

    private static MusicResponsiveHeaderRenderer? GetHeader(YoutubeMusicBrowseResponse response)
    {
        foreach (var section in GetSectionContents(response))
        {
            if (section.MusicResponsiveHeaderRenderer is { } header) return header;
            if (section.MusicEditablePlaylistDetailHeaderRenderer?.Header?.MusicResponsiveHeaderRenderer
                is { } editableHeader)
                return editableHeader;
        }

        return null;
    }

    private static List<SectionListContent> GetSectionContents(YoutubeMusicBrowseResponse response)
    {
        var contents = new List<SectionListContent>();

        if (response.Contents?.SectionListRenderer?.Contents is { } direct)
            contents.AddRange(direct);

        if (response.Contents?.SingleColumnBrowseResultsRenderer?.Tabs?.FirstOrDefault()?
                .TabRenderer?.Content?.SectionListRenderer?.Contents is { } singleColumn)
            contents.AddRange(singleColumn);

        if (response.Contents?.TwoColumnBrowseResultsRenderer?.Tabs?.FirstOrDefault()?
                .TabRenderer?.Content?.SectionListRenderer?.Contents is { } twoColumn)
            contents.AddRange(twoColumn);

        if (response.Contents?.TwoColumnBrowseResultsRenderer?.SecondaryContents?
                .SectionListRenderer?.Contents is { } secondary)
            contents.AddRange(secondary);

        return contents;
    }

    private static List<MusicResponsiveListItemRenderer> GetItems(List<MusicShelfContent>? contents) =>
        contents?
            .Select(content => content.MusicResponsiveListItemRenderer)
            .OfType<MusicResponsiveListItemRenderer>()
            .ToList() ?? [];

    private static bool HasTrackCandidates(List<MusicResponsiveListItemRenderer> items) =>
        items.Any(IsTrackCandidate);

    private static bool IsTrackCandidate(MusicResponsiveListItemRenderer renderer) =>
        renderer.PlaylistItemData?.VideoId is not null
        || renderer.Overlay?.MusicItemThumbnailOverlayRenderer?.Content?
            .MusicPlayButtonRenderer?.PlayNavigationEndpoint?.WatchEndpoint?.VideoId is not null
        || renderer.NavigationEndpoint?.WatchEndpoint?.VideoId is not null
        || FindDuration(renderer) is not null;

    private static int? FindDuration(MusicResponsiveListItemRenderer renderer)
    {
        if (renderer.FixedColumns is { } fixedColumns)
        {
            foreach (var column in fixedColumns)
            {
                foreach (var run in column.Renderer?.Text?.Items ?? Enumerable.Empty<Run>())
                {
                    if (YoutubeMusicSearchPage.ParseTime(run.Text) is { } duration) return duration;
                }
            }
        }

        if (renderer.FlexColumns is { } flexColumns)
        {
            foreach (var column in flexColumns)
            {
                foreach (var run in column.Renderer?.Text?.Items ?? Enumerable.Empty<Run>())
                {
                    if (YoutubeMusicSearchPage.ParseTime(run.Text) is { } duration) return duration;
                }
            }
        }

        return null;
    }

    private static Run? FindAlbumRun(MusicResponsiveListItemRenderer renderer) =>
        renderer.FlexColumns?
            .SelectMany(column => column.Renderer?.Text?.Items ?? Enumerable.Empty<Run>())
            .FirstOrDefault(run => run.NavigationEndpoint?.BrowseEndpoint?.PageType
                ?.Contains("ALBUM", StringComparison.Ordinal) == true);
    #endregion
}
