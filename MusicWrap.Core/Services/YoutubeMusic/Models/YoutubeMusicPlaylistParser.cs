using System;
using System.Collections.Generic;
using System.Text;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

internal static class YoutubeMusicPlaylistParser
{
    public static YoutubeMusicPlaylistResult ParsePlaylist(YoutubeMusicBrowseResponse response, string playlistId)
    {
        var primarySection = response.Contents?
            .TwoColumnBrowseResultsRenderer?.Tabs?.FirstOrDefault()?
            .TabRenderer?.Content?.SectionListRenderer;
        var firstColumn = primarySection?.Contents ?? [];

        var baseSection = firstColumn.FirstOrDefault(section =>
            section.MusicResponsiveHeaderRenderer is not null
            || section.MusicEditablePlaylistDetailHeaderRenderer is not null);
        var header = baseSection?.MusicResponsiveHeaderRenderer
            ?? baseSection?.MusicEditablePlaylistDetailHeaderRenderer?.Header?.MusicResponsiveHeaderRenderer
            ?? throw new InvalidOperationException("PLAYLIST_PRIVATE");

        var title = header.Title?.Items?.FirstOrDefault()?.Text
            ?? throw new InvalidOperationException("PLAYLIST_PRIVATE");
        var thumbnail = header.Thumbnail?.GetBestThumbnail()
            ?? throw new InvalidOperationException("PLAYLIST_PRIVATE");

        var description =
            JoinRuns(baseSection?.MusicEditablePlaylistDetailHeaderRenderer?.Header?
                .MusicDetailHeaderRenderer?.Description?.Items)
            ?? firstColumn
                .Select(section => JoinRuns(section.MusicDescriptionShelfRenderer?.Description?.Items))
                .FirstOrDefault(text => text is not null);

        var secondarySection = response.Contents?
            .TwoColumnBrowseResultsRenderer?.SecondaryContents?.SectionListRenderer;
        var secondaryContents = secondarySection?.Contents ?? [];

        var songContents = secondaryContents.SelectMany(GetPlaylistSongContents)
            .Concat(firstColumn.SelectMany(GetPlaylistSongContents))
            .ToList();

        var songsContinuation = secondaryContents
            .Select(GetPlaylistSongContinuation)
            .Concat(firstColumn.Select(GetPlaylistSongContinuation))
            .FirstOrDefault(token => token is not null);

        var continuation = songsContinuation
            ?? secondarySection?.Continuations.GetContinuation()
            ?? primarySection?.Continuations.GetContinuation();

        var firstStraplineRun = header.StraplineTextOne?.Items?.FirstOrDefault();
        var author = firstStraplineRun?.Text is { } authorName
            ? new ArtistRef(
                authorName,
                firstStraplineRun.NavigationEndpoint?.BrowseEndpoint?.BrowseId)
            : null;

        var playlist = new Playlist
        {
            Id = playlistId,
            Title = title,
            Thumbnail = thumbnail,
            Author = author,
            SongCountText = header.SecondSubtitle?.Items?.FirstOrDefault()?.Text,
            Description = description,
        };

        var songs = DistinctByPlaylistEntry(songContents
            .Select(content => ParsePlaylistSong(content, playlistId))
            .OfType<Song>());

        return new YoutubeMusicPlaylistResult(playlist, songs, NormalizeContinuation(continuation));
    }

    public static YoutubeMusicPlaylistContinuationResult ParseContinuation(
        YoutubeMusicBrowseResponse response,
        string? playlistId = null)
    {
        var appendedContents = (response.OnResponseReceivedActions ?? [])
            .FirstOrDefault()?.AppendContinuationItemsAction?.ContinuationItems ?? [];
        var sectionContinuation = response.ContinuationContents?.SectionListContinuation;

        var candidates = new List<PlaylistContinuationCandidate>
        {
            new(
                Contents: (sectionContinuation?.Contents ?? [])
                    .SelectMany(GetPlaylistSongContents)
                    .Concat(appendedContents)
                    .ToList(),
                Continuation: sectionContinuation?.Continuations.GetContinuation()
                    ?? appendedContents.GetContinuation()),
            new(
                Contents: response.ContinuationContents?
                    .MusicPlaylistShelfContinuation?.Contents?.ToList() ?? [],
                Continuation: response.ContinuationContents?
                    .MusicPlaylistShelfContinuation?.Continuations.GetContinuation()),
            new(
                Contents: response.ContinuationContents?
                    .MusicShelfContinuation?.Contents?.ToList() ?? [],
                Continuation: response.ContinuationContents?
                    .MusicShelfContinuation?.Continuations.GetContinuation()),
            new(
                Contents: appendedContents,
                Continuation: appendedContents.GetContinuation()),
        }
        .Select(candidate => candidate with
        {
            Songs = DistinctByPlaylistEntry(candidate.Contents
                .Select(content => ParsePlaylistSong(content, playlistId))
                .OfType<Song>()),
        })
        .ToList();

        var selected = candidates.FirstOrDefault(candidate => candidate.Songs is { Count: > 0 })
            ?? candidates.FirstOrDefault(candidate => candidate.Contents.Count > 0);

        return new YoutubeMusicPlaylistContinuationResult(
            selected?.Songs ?? [],
            NormalizeContinuation(selected?.Continuation));
    }

    private sealed record PlaylistContinuationCandidate(
        List<MusicShelfContent> Contents,
        string? Continuation,
        List<Song>? Songs = null);

    private static IEnumerable<MusicShelfContent> GetPlaylistSongContents(SectionListContent section)
    {
        if (section.MusicPlaylistShelfRenderer?.Contents is { } playlistShelfContents)
            foreach (var content in playlistShelfContents) yield return content;
        if (section.MusicShelfRenderer?.Contents is { } shelfContents)
            foreach (var content in shelfContents) yield return content;
        if (section.ItemSectionRenderer?.Contents is not { } itemContents) yield break;

        foreach (var content in itemContents)
        {
            if (content.MusicResponsiveListItemRenderer is { } renderer)
                yield return new MusicShelfContent { MusicResponsiveListItemRenderer = renderer };
            if (content.MusicShelfRenderer?.Contents is { } nestedContents)
                foreach (var nested in nestedContents) yield return nested;
        }
    }

    private static string? GetPlaylistSongContinuation(SectionListContent section)
    {
        string? continuation = null;
        if (section.MusicPlaylistShelfRenderer is { } playlistShelf)
            continuation = playlistShelf.Contents.GetContinuation()
                ?? playlistShelf.Continuations.GetContinuation();
        if (continuation is null && section.MusicShelfRenderer is { } shelf)
            continuation = shelf.Contents.GetContinuation()
                ?? shelf.Continuations.GetContinuation();
        if (continuation is not null) return continuation;

        foreach (var content in section.ItemSectionRenderer?.Contents ?? [])
        {
            if (content.MusicShelfRenderer is not { } nestedShelf) continue;
            continuation = nestedShelf.Contents.GetContinuation()
                ?? nestedShelf.Continuations.GetContinuation();
            if (continuation is not null) return continuation;
        }

        return null;
    }

    private static Song? ParsePlaylistSong(MusicShelfContent content, string? playlistId) =>
        content.MusicResponsiveListItemRenderer is { } responsive
            ? ParseResponsiveSong(responsive, playlistId)
            : content.MusicMultiRowListItemRenderer is { } multiRow
                ? ParseEpisodeSong(multiRow)
                : null;

    // Port de PlaylistPage.fromMusicResponsiveListItemRenderer + toSongItem(albumColumnIndex = 2)
    private static Song? ParseResponsiveSong(MusicResponsiveListItemRenderer renderer, string? playlistId)
    {
        if (playlistId is not null && !BelongsToPlaylist(renderer, playlistId)) return null;

        var endpoint = renderer.ResolvedWatchEndpoint;
        var videoId = renderer.PlaylistItemData?.VideoId ?? endpoint?.VideoId;
        if (videoId is null) return null;

        var thumbnail = renderer.Thumbnail?.GetBestThumbnail();
        if (thumbnail is null) return null;

        var title = JoinRuns(renderer.FlexColumns?.FirstOrDefault()?.Renderer?.Text?.Items);
        if (string.IsNullOrWhiteSpace(title)) return null;

        var metadataGroups = MetadataGroups(renderer);
        var artistsGroup = metadataGroups.FirstOrDefault(group => ToArtists(group, allowUnlinked: false).Count > 0);
        var artists = artistsGroup is not null
            ? ToArtists(artistsGroup)
            : ArtistsFromColumn(renderer, 1);

        var album = AlbumFromColumn(renderer, 2)
            ?? metadataGroups.Select(ToAlbum).FirstOrDefault(candidate => candidate is not null);

        return new Song
        {
            Id = videoId,
            Title = title,
            Thumbnail = thumbnail,
            Explicit = YoutubeMusicSearchPage.IsExplicit(renderer.Badges),
            Artists = artists,
            Album = album,
            DurationSeconds = FixedDuration(renderer) ?? DurationFromGroups(metadataGroups),
            VideoType = YoutubeMusicSearchPage.ToVideoType(
                endpoint?.WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType),
            SetVideoId = renderer.PlaylistItemData?.PlaylistSetVideoId ?? endpoint?.PlaylistSetVideoId,
            IsPodcast = renderer.IsEpisode,
        };
    }

    // Port de MusicResponsiveListItemRenderer.belongsToPlaylist
    private static bool BelongsToPlaylist(MusicResponsiveListItemRenderer renderer, string playlistId)
    {
        var expectedPlaylistId = YoutubeMusicSearchPage.RemovePrefix(playlistId, "VL");
        var endpoint = renderer.ResolvedWatchEndpoint;
        var endpointPlaylistId = YoutubeMusicSearchPage.RemovePrefix(endpoint?.PlaylistId, "VL");

        if (!string.IsNullOrWhiteSpace(renderer.PlaylistItemData?.PlaylistSetVideoId))
            return endpointPlaylistId is null || endpointPlaylistId == expectedPlaylistId;

        if (endpointPlaylistId != expectedPlaylistId) return false;
        return !string.IsNullOrWhiteSpace(endpoint?.PlaylistSetVideoId) || endpoint?.Index is not null;
    }

    // Port de EpisodeItem.toPlaylistSongItem (episodios dentro de una playlist)
    private static Song? ParseEpisodeSong(MusicMultiRowListItemRenderer renderer)
    {
        var endpoint = renderer.OnTap?.AnyWatchEndpoint
            ?? renderer.Overlay?.MusicItemThumbnailOverlayRenderer?.Content?
                .MusicPlayButtonRenderer?.PlayNavigationEndpoint?.AnyWatchEndpoint;
        var videoId = endpoint?.VideoId;
        if (string.IsNullOrWhiteSpace(videoId)) return null;

        var title = JoinRuns(renderer.Title?.Items)?.Trim();
        if (string.IsNullOrWhiteSpace(title)) return null;

        var thumbnail = renderer.Thumbnail?.GetBestThumbnail();
        if (thumbnail is null) return null;

        var podcast = ToPodcastArtist(renderer.Subtitle?.Items);
        return new Song
        {
            Id = videoId,
            Title = title,
            Thumbnail = thumbnail,
            Artists = podcast is null ? [] : [podcast],
            Album = podcast?.Id is { } podcastId
                ? new AlbumRef(podcast.Name, podcastId)
                : null,
            SetVideoId = endpoint?.PlaylistSetVideoId,
            IsPodcast = true,
            VideoType = YoutubeMusicSearchPage.ToVideoType(
                endpoint?.WatchEndpointMusicSupportedConfigs?.WatchEndpointMusicConfig?.MusicVideoType),
        };
    }

    private static List<Song> DistinctByPlaylistEntry(IEnumerable<Song> songs) =>
        songs.DistinctBy(song =>
            string.IsNullOrWhiteSpace(song.SetVideoId) ? song.Id : song.SetVideoId).ToList();

    private static List<List<Run>> MetadataGroups(MusicResponsiveListItemRenderer renderer) =>
        (renderer.FlexColumns ?? [])
            .Skip(1)
            .SelectMany(column => column.Renderer?.Text?.Items is { } runs
                ? YoutubeMusicSearchPage.SplitBySeparator(runs)
                : [])
            .ToList();

    private static int? FixedDuration(MusicResponsiveListItemRenderer renderer) =>
        YoutubeMusicSearchPage.ParseTime(renderer.FixedColumns?.FirstOrDefault()?
            .Renderer?.Text?.Items?.FirstOrDefault()?.Text);

    private static int? DurationFromGroups(List<List<Run>> groups)
    {
        for (var groupIndex = groups.Count - 1; groupIndex >= 0; groupIndex--)
        {
            var group = groups[groupIndex];
            for (var runIndex = group.Count - 1; runIndex >= 0; runIndex--)
                if (YoutubeMusicSearchPage.ParseTime(group[runIndex].Text) is { } duration)
                    return duration;
        }

        return null;
    }

    private static List<ArtistRef> ArtistsFromColumn(MusicResponsiveListItemRenderer renderer, int index)
    {
        var runs = (renderer.FlexColumns ?? []).ElementAtOrDefault(index)?.Renderer?.Text?.Items;
        if (runs is null) return [];
        var group = YoutubeMusicSearchPage.SplitBySeparator(runs).FirstOrDefault();
        return group is null ? [] : ToArtists(group);
    }

    private static AlbumRef? AlbumFromColumn(MusicResponsiveListItemRenderer renderer, int index) =>
        (renderer.FlexColumns ?? []).ElementAtOrDefault(index)?.Renderer?.Text?.Items is { } runs
            ? ToAlbum(runs)
            : null;

    // Port de PlaylistPage.kt: List<Run>.toArtists(allowUnlinked)
    private static List<ArtistRef> ToArtists(List<Run>? runs, bool allowUnlinked = true)
    {
        if (runs is null) return [];
        var artists = new List<ArtistRef>();
        foreach (var run in YoutubeMusicSearchPage.OddElements(runs))
        {
            var browse = run.NavigationEndpoint?.BrowseEndpoint;
            if (browse is null)
            {
                if (!allowUnlinked || run.NavigationEndpoint is not null) continue;
            }
            else if (!browse.IsArtistEndpoint
                     && browse.PageType != MusicPageType.LibraryArtist
                     && browse.BrowseId?.StartsWith("UC", StringComparison.Ordinal) != true
                     && !browse.IsPodcastShowEndpoint)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(run.Text)
                || YoutubeMusicSearchPage.ParseTime(run.Text) is not null)
                continue;

            artists.Add(new ArtistRef(run.Text, browse?.BrowseId));
        }

        return artists;
    }

    // Port de PlaylistPage.kt: List<Run>.toAlbum()
    private static AlbumRef? ToAlbum(List<Run> runs)
    {
        foreach (var run in runs)
        {
            var browse = run.NavigationEndpoint?.BrowseEndpoint;
            if (browse is null) continue;
            if (!browse.IsAlbumEndpoint
                && browse.BrowseId?.StartsWith("MPREb_", StringComparison.Ordinal) != true
                && !browse.IsPodcastShowEndpoint)
                continue;
            if (string.IsNullOrWhiteSpace(run.Text)) continue;
            if (YoutubeMusicSearchPage.ParseTime(run.Text) is not null) continue;
            return new AlbumRef(run.Text, browse.BrowseId);
        }

        return null;
    }

    private static ArtistRef? ToPodcastArtist(List<Run>? runs)
    {
        if (runs is null) return null;

        var show = runs.FirstOrDefault(run =>
            run.NavigationEndpoint?.BrowseEndpoint?.IsPodcastShowEndpoint == true);
        if (show?.Text is { } showName)
            return new ArtistRef(showName, show.NavigationEndpoint?.BrowseEndpoint?.BrowseId);

        foreach (var run in runs)
        {
            var browse = run.NavigationEndpoint?.BrowseEndpoint;
            if (browse is null) continue;
            if (!browse.IsPodcastShowEndpoint && !browse.IsArtistEndpoint
                && browse.BrowseId?.StartsWith("UC", StringComparison.Ordinal) != true)
                continue;
            if (run.Text is { } name) return new ArtistRef(name, browse.BrowseId);
        }

        return null;
    }

    private static string? JoinRuns(List<Run>? runs) =>
        runs is null ? null : string.Concat(runs.Select(run => run.Text));

    private static string? NormalizeContinuation(string? token) =>
        string.IsNullOrWhiteSpace(token) ? null : token;
}
