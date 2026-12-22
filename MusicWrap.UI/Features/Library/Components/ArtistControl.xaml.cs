using System.Windows;
using System.Windows.Controls;
using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.UI.Shared.Services;

namespace MusicWrap.UI.Features.Library.Components
{
    /// <summary>
    /// Lógica de interacción para ArtistControl.xaml
    /// </summary>
    public partial class ArtistControl : UserControl
    {
        private readonly ContextMenuFactory _menuFactory;
        private readonly ILibraryService _libraryService;
        private readonly MusicPlayerService _playerService;
        public ArtistControl()
        {
            InitializeComponent();
            _menuFactory = App.Services.GetRequiredService<ContextMenuFactory>();
            _libraryService = App.Services.GetRequiredService<ILibraryService>();
            _playerService = App.Services.GetRequiredService<MusicPlayerService>();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            // nothing for now
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is not ArtistData data)
                return;

            var trackIds = _libraryService.GetTrackIdsForArtist(data.Id).ToList();

            ArtistControlRoot.ContextMenu = _menuFactory.Create(
                () => trackIds,
                ContextMenuType.Playback | ContextMenuType.AddToQueue
                );
        }

        private void OnPlayClick(object sender, RoutedEventArgs e)
        {
            if (DataContext is not ArtistData data) return;
            
             if (HasTrackPlaying(data.Id))
            {
                _playerService.TogglePlayPause();
            }
            else
            {
                var tracks = _libraryService.GetTrackIdsForArtist(data.Id);
                if (tracks == null || tracks.Count == 0) return;

                _playerService.SetQueue(tracks);
                _playerService.PlayIndex(0);
            }

            UpdatePlayPauseButtonState();
            e.Handled = true;
        }
        
        private void UpdatePlayPauseButtonState()
        {
            if (DataContext is not ArtistData data) return;
            var hasTrackPlaying = HasTrackPlaying(data.Id);
            PlayPauseButton.Icon = hasTrackPlaying && _playerService.IsPlaying ? "\xF8AE" : "\xF5B0";
        }

        private bool HasTrackPlaying(int artistId)
        {
            var currentTrackId = _playerService.CurrentTrackId;
            var track = _libraryService.GetTrackById(currentTrackId);
            if (track is null) return false;
            return track.ArtistIds.Contains(artistId);
        }
    }

    #region Models
    public class ArtistData
    {
        public int Id { get; set; }
        public required string Name { get; set; }
        public required string Image { get; set; }
    }
    #endregion
}
