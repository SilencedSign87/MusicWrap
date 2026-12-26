using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Search;
using MusicWrap.Core.Services.Youtube;
using MusicWrap.UI.Features.Providers.models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using YouTubeMusicAPI.Models.Search;

namespace MusicWrap.UI.Features.Providers.ViewModels
{
    public partial class YoutubeIndexViewModel : ObservableObject
    {
        private readonly SearchService _searchService;
        private readonly YoutubeMusicEngine _ytmEngine;

        [ObservableProperty] public partial SearchResult? TopResult { get; set; }
        [ObservableProperty] public partial ObservableCollection<SongSearchResult> Tracks { get; set; } = [];
        [ObservableProperty] public partial ObservableCollection<AlbumSearchResult> Albums { get; set; } = [];
        [ObservableProperty] public partial ObservableCollection<ArtistSearchResult> Artists { get; set; } = [];
        [ObservableProperty] public partial ObservableCollection<CommunityPlaylistSearchResult> Playlists { get; set; } = [];
        [ObservableProperty] public partial ObservableCollection<VideoSearchResult> Videos { get; set; } = [];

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
            Tracks.Clear();
            Albums.Clear();
            Artists.Clear();
            Playlists.Clear();
            Videos.Clear();

            try
            {
                var data = await _ytmEngine.SearchResultsAsync(query);
                TopResult = data.TopResult;

                Tracks = [with(data.Tracks.Cast<SongSearchResult>())];
                Albums = [with(data.Albums.Cast<AlbumSearchResult>())];
                Artists = [with(data.Artists.Cast<ArtistSearchResult>())];
                Playlists = [with(data.Playlists.Cast<CommunityPlaylistSearchResult>())];
                Videos = [with(data.Videos.Cast<VideoSearchResult>())];
            }
            finally
            {
                Workspace.IsLoading = false;
            }
        }
    }
}
