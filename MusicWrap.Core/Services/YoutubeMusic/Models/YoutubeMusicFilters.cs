namespace MusicWrap.Core.Services.YoutubeMusic.Models;

public enum YoutubeMusicSearchFilter
{
    Song,
    Video,
    Album,
    Artist,
    Podcast,
    FeaturedPlaylist,
    CommunityPlaylist,
}


internal static class YoutubeMusicSearchFilterParams
{
    public static string ToParam(this YoutubeMusicSearchFilter filter) => filter switch
    {
        YoutubeMusicSearchFilter.Song => "EgWKAQIIAWoKEAkQBRAKEAMQBA%3D%3D",
        YoutubeMusicSearchFilter.Video => "EgWKAQIQAWoKEAkQChAFEAMQBA%3D%3D",
        YoutubeMusicSearchFilter.Album => "EgWKAQIYAWoKEAkQChAFEAMQBA%3D%3D",
        YoutubeMusicSearchFilter.Artist => "EgWKAQIgAWoKEAkQChAFEAMQBA%3D%3D",
        YoutubeMusicSearchFilter.Podcast => "EgWKAQJQAWoKEAkQChAFEAMQBA%3D%3D",
        YoutubeMusicSearchFilter.FeaturedPlaylist => "EgeKAQQoADgBagwQDhAKEAMQBRAJEAQ%3D",
        YoutubeMusicSearchFilter.CommunityPlaylist => "EgeKAQQoAEABagoQAxAEEAoQCRAF",
        _ => throw new ArgumentOutOfRangeException(nameof(filter)),
    };
}
