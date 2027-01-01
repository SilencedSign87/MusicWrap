using MusicWrap.Core.Services.YoutubeMusic.Models;

internal static class YoutubeMusicSearchSummaryPage
{
    public static YoutubeMusicSearchSummary Parse(YoutubeMusicSearchResponse response)
    {
        var topItems = new List<SearchItem>();

        var sections = response.Contents?
            .TabbedSearchResultsRenderer?.Tabs?.FirstOrDefault()?
            .TabRenderer?.Content?.SectionListRenderer?.Contents;

        if (sections is not null)
        {
            foreach (var section in sections)
            {
                if (section.MusicCardShelfRenderer is { } card)
                {
                    topItems.AddRange(ItemsFromMusicCardShelfRenderer(card));
                    continue;
                }

                if (section.ItemSectionRenderer?.Contents is not { } contents) continue;

                foreach (var content in contents)
                {
                    if (content.MusicResponsiveListItemRenderer is { } renderer
                        && YoutubeMusicSearchPage.ToSearchItem(renderer) is { } item)
                        topItems.Add(item);
                }
            }
        }

        return new YoutubeMusicSearchSummary(topItems.DistinctBy(item => item.Id).ToList());
    }

    private static List<SearchItem> ItemsFromMusicCardShelfRenderer(MusicCardShelfRenderer renderer)
    {
        var items = new List<SearchItem>();

        ArtistRef? artist = null;
        var tap = renderer.OnTap?.BrowseEndpoint;
        if (tap is { IsArtistEndpoint: true } && renderer.Title?.Items is { } titleRuns)
        {
            var name = string.Concat(titleRuns.Select(run => run.Text));
            if (!string.IsNullOrWhiteSpace(name))
                artist = new ArtistRef(name, tap.BrowseId);
        }

        if (FromMusicCardShelfRenderer(renderer) is { } topItem)
            items.Add(topItem);

        if (renderer.Contents is not { } contents) return items;

        foreach (var content in contents)
        {
            if (content.MusicResponsiveListItemRenderer is not { } rendererItem) continue;
            if (YoutubeMusicSearchPage.ToSearchItem(rendererItem) is not { } item) continue;

            if (item is Song { Artists.Count: 0 } song && artist is not null)
                item = song with { Artists = [artist] };

            items.Add(item);
        }

        return items;
    }

    private static SearchItem? FromMusicCardShelfRenderer(MusicCardShelfRenderer renderer)
    {
        var tap = renderer.OnTap;
        var thumbnail = renderer.Thumbnail?.GetBestThumbnail();
        List<List<Run>> subtitle = renderer.Subtitle?.Items is { } subtitleRuns
            ? YoutubeMusicSearchPage.SplitBySeparator(subtitleRuns)
            : [];
        var titleRun = renderer.Title?.Items?.FirstOrDefault()?.Text;

        if (tap?.WatchEndpoint is { } watch)
        {
            if (thumbnail is null || watch.VideoId is null || titleRun is null) return null;

            AlbumRef? album = null;
            var albumRun = subtitle.ElementAtOrDefault(2)?.FirstOrDefault();
            if (albumRun?.Text is { } albumName
                && albumRun.NavigationEndpoint?.BrowseEndpoint?.BrowseId is { } albumBrowseId)
            {
                album = new AlbumRef(albumName, albumBrowseId);
            }

            return new Song
            {
                Id = watch.VideoId,
                Title = titleRun,
                Thumbnail = thumbnail,
                Explicit = YoutubeMusicSearchPage.IsExplicit(renderer.SubtitleBadges),
                Artists = subtitle.Select(YoutubeMusicSearchPage.ToArtists).FirstOrDefault(list => list.Count > 0) ?? [],
                Album = album,
                DurationSeconds = YoutubeMusicSearchPage.ParseTime(subtitle.LastOrDefault()?.FirstOrDefault()?.Text),
                VideoType = YoutubeMusicSearchPage.ToVideoType(watch.WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType),
            };
        }

        if (tap?.BrowseEndpoint is not { } browse) return null;

        if (browse.IsArtistEndpoint)
        {
            if (thumbnail is null || browse.BrowseId is null || titleRun is null) return null;

            return new Artist
            {
                Id = browse.BrowseId,
                Title = titleRun,
                Thumbnail = thumbnail,
            };
        }

        if (browse.IsAlbumEndpoint)
        {
            if (thumbnail is null || browse.BrowseId is null || titleRun is null) return null;

            var playlistId = renderer.Buttons?.FirstOrDefault()?
                .ButtonRenderer?.Command?.AnyWatchEndpoint?.PlaylistId;
            if (playlistId is null) return null;

            var artistGroup = subtitle.ElementAtOrDefault(1);
            if (artistGroup is null) return null;

            var artists = new List<ArtistRef>();
            for (var i = 0; i < artistGroup.Count; i += 2) // Kotlin oddElements() == index % 2 == 0
            {
                var run = artistGroup[i];
                if (run.Text is { } name)
                    artists.Add(new ArtistRef(name, run.NavigationEndpoint?.BrowseEndpoint?.BrowseId));
            }
            var releaseType = YoutubeMusicAlbumReleaseTypes.FromLabel(subtitle.Count > 0 ? string.Concat(subtitle[0].Select(run => run.Text)) : null);

            return new Album
            {
                Id = browse.BrowseId,
                Title = titleRun,
                Thumbnail = thumbnail,
                Explicit = YoutubeMusicSearchPage.IsExplicit(renderer.SubtitleBadges),
                PlaylistId = playlistId,
                Artists = artists,
                ReleaseType = releaseType,
            };
        }

        if (browse.IsPlaylistEndpoint)
        {
            if (thumbnail is null || browse.BrowseId is null) return null;

            var headerTitleRuns = renderer.Header?.MusicCardShelfHeaderBasicRenderer?.Title?.Items;
            var subtitleRuns2 = renderer.Subtitle?.Items;
            if (headerTitleRuns is null || subtitleRuns2 is null) return null;

            return new Playlist
            {
                Id = YoutubeMusicSearchPage.RemovePrefix(browse.BrowseId, "VL")!,
                Title = string.Concat(headerTitleRuns.Select(run => run.Text)),
                Thumbnail = thumbnail,
                Author = new ArtistRef(string.Join(", ", subtitleRuns2.Select(run => run.Text))),
                SongCountText = null,
            };
        }

        return null;
    }
}