using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.UI.Features.Library.ViewModels;
using MusicWrap.UI.Shared.Services;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Features.Library.Components
{
    /// <summary>
    /// Lógica de interacción para AlbumPage.xaml
    /// </summary>
    public partial class AlbumPage : UserControl
    {
        private readonly MusicPlayerService _musicPlayerService;
        private readonly ILibraryService _libraryService;
        private readonly ContextMenuFactory _menuFactory;

        private int[] TracksId = [];

        public AlbumPage()
        {
            InitializeComponent();

            _musicPlayerService = App.Services.GetRequiredService<MusicPlayerService>();
            _libraryService = App.Services.GetRequiredService<ILibraryService>();
            _menuFactory = App.Services.GetRequiredService<ContextMenuFactory>();

            Loaded += AlbumPage_Loaded;
            Unloaded += AlbumPage_Unloaded;
        }

        private void AlbumPage_Unloaded(object sender, RoutedEventArgs e)
        {
            _musicPlayerService.QueueChanged -= _musicPlayerService_QueueChanged;
        }

        private void AlbumPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is AlbumData data)
            {
                TracksId = GetAllAlbumTracksId(data.Id);

                RootBorder.ContextMenu = _menuFactory.Create(
                    () => [.. TracksId],
                    ContextMenuType.Playback | ContextMenuType.AddToQueue | ContextMenuType.AddToPlaylist | ContextMenuType.TrackProperties
                    );
            }
            _musicPlayerService.QueueChanged += _musicPlayerService_QueueChanged;

            UpdatePlayPauseButtonState();
        }

        private void _musicPlayerService_QueueChanged(object? sender, int[] e)
        {
            UpdatePlayPauseButtonState();
        }

        private int[] GetAllAlbumTracksId(int albumId)
        {
            return _libraryService.GetTrackQueueForAlbum(albumId).ToArray();
        }

        private void OnPlayPauseButtonClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is not AlbumData albumData) return;

            if (HasATrackPlaying() && _musicPlayerService.IsPlaying)
            {
                _musicPlayerService.Pause();
            }
            else
            {
                var tracks = _libraryService.GetTracksForAlbum(albumData.Id);
                if (tracks == null || tracks.Length == 0) return;

                _musicPlayerService.SetQueue(tracks);
                _musicPlayerService.PlayIndex(0);
            }

            e.Handled = true;
        }
        private void UpdatePlayPauseButtonState()
        {
            if (DataContext is not AlbumData albumData) return;
            var hasTrackPlaying = HasATrackPlaying();
            PlayPauseButton.Icon = hasTrackPlaying && _musicPlayerService.IsPlaying ? "\xF8AE" : "\xF5B0";
        }
        private bool HasATrackPlaying()
        {
            var currentTrackId = _musicPlayerService.CurrentTrackId;
            var albumTracks = _libraryService.GetTrackQueueForAlbum((DataContext as AlbumData)?.Id ?? 0);
            return albumTracks.Contains(currentTrackId);
        }
    }
}




