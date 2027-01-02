using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.YoutubeMusic;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.UI.Features.Providers.Models;

namespace MusicWrap.UI.Features.Providers.ViewModels.Youtube
{
    public partial class YoutubeAlbumViewModel : ObservableObject
    {
        private readonly YoutubeMusicEngine _ytmEngine;
        private readonly YoutubeWorkspace _workspace;

        [ObservableProperty] public partial Album? CurrentAlbum { get; set; }
        [ObservableProperty] public partial IReadOnlyList<NumberedTrack> Tracks { get; set; } = [];
        [ObservableProperty] public partial IReadOnlyList<Album> OtherVersions { get; set; } = [];

        public YoutubeAlbumViewModel(YoutubeMusicEngine ytmEngine, YoutubeWorkspace workspace)
        {
            _ytmEngine = ytmEngine;
            _workspace = workspace;
        }

        public async Task LoadAsync(string albumId, CancellationToken cancellationToken = default)
        {
            _workspace.IsLoading = true;

            CurrentAlbum = null;
            Tracks = [];
            OtherVersions = [];

            try
            {
                var result = await _ytmEngine.GetAlbumAsync(albumId, true, cancellationToken);

                if (result is Some<YoutubeMusicAlbumResult>(var albumPage))
                {
                    CurrentAlbum = albumPage.Album;
                    Tracks = [.. albumPage.Songs.Select((song, i) => new NumberedTrack(i + 1, song))];
                    OtherVersions = albumPage.OtherVersions;
                }
            }
            finally
            {
                _workspace.IsLoading = false;
            }

        }

        [RelayCommand]
        private void OpenAlbum(string albumId)
        {
            _workspace.Navigate(YoutubePageType.Album, albumId);
        }
    }
}
