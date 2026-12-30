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
        [ObservableProperty] public partial ObservableCollection<YoutubeMusicSearchSection> Sections { get; set; } = [];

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
            Sections.Clear();

            try
            {
                var data = await _ytmEngine.SearchResultsAsync(query);

                TopResult = data.TopResult;

                var sections = new[]{
                    new YoutubeMusicSearchSection("Songs",     "\uE8D6", data.Tracks.Cast<object>(),    400),
                    new YoutubeMusicSearchSection("Artists",   "\uE77B", data.Artists.Cast<object>(),   150),
                    new YoutubeMusicSearchSection("Albums",    "\uE93C", data.Albums.Cast<object>(),    166),
                    new YoutubeMusicSearchSection("Videos",    "\uEA69", data.Videos.Cast<object>(),    400),
                    new YoutubeMusicSearchSection("Playlists", "\uEA37", data.Playlists.Cast<object>(), 166),
                };

                Sections = [with(
                    sections.Where(s => s.Count > 0)
                            .OrderBy(s => s.Count))];
            }
            finally
            {
                Workspace.IsLoading = false;
            }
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
