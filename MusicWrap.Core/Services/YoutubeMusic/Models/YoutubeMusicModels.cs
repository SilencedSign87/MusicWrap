using MusicWrap.Data.Helpers;

namespace MusicWrap.Core.Services.YoutubeMusic.Models;

public enum SearchCategory
{
    Song,
    Album,
    Artist,
    Playlist,
    Podcast,
    Episode,
}

public abstract record SearchItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public Thumbnail? Thumbnail { get; init; }
    public bool Explicit { get; init; }
    public abstract string ShareLink { get; }

    public abstract SearchCategory Category { get; }
}


public sealed record Thumbnail(string Url, int? Width = null, int? Height = null);


public sealed record ArtistRef(string Name, string? Id = null);
public sealed record Artist : SearchItem
{
    public override string ShareLink => $"https://music.youtube.com/channel/{Id}";
    public override SearchCategory Category => SearchCategory.Artist;
}


public sealed record AlbumRef(string Name, string? Id = null);
public sealed record Album : SearchItem
{
    public required string PlaylistId { get; init; }
    public IReadOnlyList<ArtistRef>? Artists { get; init; }
    public YoutubeMusicAlbumReleaseType ReleaseType { get; init; } = YoutubeMusicAlbumReleaseType.Album;
    public int? Year { get; init; }
    public override string ShareLink => $"https://music.youtube.com/playlist?list={PlaylistId}";
    public override SearchCategory Category => SearchCategory.Album;

    public string ArtistsText => string.Join(", ", Artists?.Select(a => a.Name) ?? []);
    public string ReleaseTypeText => ReleaseType switch
    {
        YoutubeMusicAlbumReleaseType.Single => "Single",
        YoutubeMusicAlbumReleaseType.Ep => "EP",
        _ => "Album"
    };
}

public sealed record Song : SearchItem
{
    public required IReadOnlyList<ArtistRef> Artists { get; init; }
    public AlbumRef? Album { get; init; }
    public int? DurationSeconds { get; init; }
    public long? ViewCount { get; init; }
    public string? ViewCountText { get; init; }
    public override string ShareLink => $"https://music.youtube.com/watch?v={Id}";
    public override SearchCategory Category => SearchCategory.Song;

    public YoutubeMusicVideoType VideoType { get; init; }
    public bool IsVideo => VideoType is YoutubeMusicVideoType.Omv or YoutubeMusicVideoType.Ugc;
    public string? SetVideoId { get; init; }
    public bool IsPodcast { get; init; }

    public string ArtistsText => string.Join(", ", Artists.Select(a => a.Name));
    public string DurationText => DurationSeconds.HasValue
        ? FormatHelpers.FormatDuration(DurationSeconds.Value) : string.Empty;
}



public sealed record Playlist : SearchItem
{
    public ArtistRef? Author { get; init; }
    public string? SongCountText { get; init; }
    public long? ViewCount { get; init; }
    public string? Description { get; init; }
    public override string ShareLink => $"https://music.youtube.com/playlist?list={Id}";
    public override SearchCategory Category => SearchCategory.Playlist;
}


public sealed record Podcast : SearchItem
{
    public string? PlaylistId { get; init; }
    public ArtistRef? Author { get; init; }
    public override string ShareLink => PlaylistId is null
        ? $"https://music.youtube.com/browse/{Id}"
        : $"https://music.youtube.com/playlist?list={PlaylistId}";
    public override SearchCategory Category => SearchCategory.Podcast;
}


public sealed record Episode : SearchItem
{
    public string? BrowseId { get; init; }
    public ArtistRef? Podcast { get; init; }
    public string? DateText { get; init; }
    public int? DurationSeconds { get; init; }
    public override string ShareLink => $"https://music.youtube.com/watch?v={Id}";
    public override SearchCategory Category => SearchCategory.Episode;
}


public enum YoutubeMusicAlbumReleaseType
{
    Album,
    Single,
    Ep,
}
public enum YoutubeMusicVideoType
{
    Unknown,
    Atv,    // track / art track -> song
    Omv,    // official music video
    Ugc,    // user generated video
}
public static class YoutubeMusicAlbumReleaseTypes
{
    public static YoutubeMusicAlbumReleaseType FromLabel(string? label) =>
        (label?.Trim().ToLowerInvariant()) switch
        {
            "single" or "singles" => YoutubeMusicAlbumReleaseType.Single,
            "ep" or "eps" => YoutubeMusicAlbumReleaseType.Ep,
            _ => YoutubeMusicAlbumReleaseType.Album,
        };
}

#region Results

public sealed record YoutubeMusicSearchResult(IReadOnlyList<SearchItem> Items, string? Continuation = null);

public sealed record YoutubeMusicSearchSummary(IReadOnlyList<SearchItem> Topresults);

public sealed record YoutubeMusicSearchSection(
    YoutubeMusicSearchFilter Filter,
    IReadOnlyList<SearchItem> Items,
    string? Continuation = null);

public sealed record YoutubeMusicSearchAllResult(
    IReadOnlyList<SearchItem> TopResults,
    IReadOnlyList<YoutubeMusicSearchSection> Sections);

public sealed record YoutubeMusicAlbumResult(
    Album Album,
    IReadOnlyList<Song> Songs,
    IReadOnlyList<Album> OtherVersions);

public sealed record YoutubeMusicPlaylistResult(
    Playlist Playlist,
    IReadOnlyList<Song> Songs,
    string? Continuation = null);
public sealed record YoutubeMusicPlaylistContinuationResult(
    IReadOnlyList<Song> Songs,
    string? Continuation = null);

#endregion