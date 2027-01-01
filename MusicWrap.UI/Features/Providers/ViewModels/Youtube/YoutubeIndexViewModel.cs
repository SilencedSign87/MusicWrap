using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.Search;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.UI.Features.Providers.Models;
using System.Diagnostics;

using YTMPlaylist = MusicWrap.Core.Services.YoutubeMusic.Models.Playlist;

namespace MusicWrap.UI.Features.Providers.ViewModels
{
    public partial class YoutubeIndexViewModel : ObservableObject, IDisposable
    {
        private readonly SearchService _searchService;
        private readonly YoutubeMusicEngine _ytmEngine;

        [ObservableProperty] public partial SearchItem? TopResult { get; set; } = null;
        [ObservableProperty] public partial List<Song> Tracks { get; set; } = [];
        [ObservableProperty] public partial List<Song> Videos { get; set; } = [];
        [ObservableProperty] public partial List<Artist> Artists { get; set; } = [];
        [ObservableProperty] public partial List<Album> Albums { get; set; } = [];
        [ObservableProperty] public partial List<Podcast> Podcasts { get; set; } = [];
        [ObservableProperty] public partial List<YTMPlaylist> Playlists { get; set; } = [];

        public YoutubeWorkspace Workspace { get; }

        public YoutubeIndexViewModel(YoutubeWorkspace workspace, SearchService searchService, YoutubeMusicEngine ytmEngine)
        {
            Workspace = workspace;
            _searchService = searchService;
            _ytmEngine = ytmEngine;

            _searchService.SearchSubmitted += OnSearchSubmitted;

            _ = Search(_searchService.ActiveQuery);

        }

        private async void OnSearchSubmitted(object? sender, string e)
        {
            Workspace.Navigate(YoutubePageType.Search, null);// reset stack
            await Search(e);
        }

        public async Task Search(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                Debug.WriteLine("Search query is empty.");
                return;
            }
            Workspace.IsLoading = true;

            TopResult = null;
            Tracks = [];
            Videos = [];
            Artists = [];
            Albums = [];
            Podcasts = [];
            Playlists = [];

            try
            {
                var data = await _ytmEngine.SearchAllAsync(query);

                if (data is Some<YoutubeMusicSearchAllResult>(var results))
                {
                    TopResult = results.TopResults[0];
                    var resultTracks = results.Sections.FirstOrDefault(s => s.Filter == YoutubeMusicSearchFilter.Song);
                    if (resultTracks is not null)
                    {
                        Tracks = [.. resultTracks.Items.Cast<Song>().Where(s => !s.IsVideo)];
                        Videos = [.. resultTracks.Items.Cast<Song>().Where(s => s.IsVideo)];
                    }
                    var resultArtists = results.Sections.FirstOrDefault(s => s.Filter == YoutubeMusicSearchFilter.Artist);
                    if (resultArtists is not null)
                    {
                        Artists = [.. resultArtists.Items.Cast<Artist>()];
                    }
                    var resultAlbums = results.Sections.FirstOrDefault(s => s.Filter == YoutubeMusicSearchFilter.Album);
                    if (resultAlbums is not null)
                    {
                        Albums = [.. resultAlbums.Items.Cast<Album>()];
                    }
                    var resultPodcasts = results.Sections.FirstOrDefault(s => s.Filter == YoutubeMusicSearchFilter.Podcast);
                    if (resultPodcasts is not null)
                    {
                        Podcasts = [.. resultPodcasts.Items.Cast<Podcast>()];
                    }
                    var resultPlaylists = results.Sections.FirstOrDefault(s => s.Filter == YoutubeMusicSearchFilter.FeaturedPlaylist);
                    if (resultPlaylists is not null)
                    {
                        Playlists = [.. resultPlaylists.Items.Cast<YTMPlaylist>()];
                    }
                }
            }
            finally
            {
                Workspace.IsLoading = false;
            }
        }

        public void Dispose()
        {
            _searchService.SearchSubmitted -= OnSearchSubmitted;
        }
    }

    public sealed class YoutubeMusicSearchSection(
        string title,
        string iconGlyph,
        IEnumerable<object> items,
        double minItemWidth)
    {
        public string Title { get; } = title;
        public string IconGlyph { get; } = iconGlyph;
        public IEnumerable<object> Items { get; } = items;
        public double MinItemWidth { get; } = minItemWidth;
        public int Count { get; } = items.Count();
    }
}
