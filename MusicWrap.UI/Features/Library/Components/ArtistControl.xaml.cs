using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Library;
using MusicWrap.UI.Shared.Services;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace MusicWrap.UI.Features.Library.Components
{
    /// <summary>
    /// Lógica de interacción para ArtistControl.xaml
    /// </summary>
    public partial class ArtistControl : UserControl
    {
        private readonly ContextMenuFactory _menuFactory;
        private readonly ILibraryService _libraryService;
        public ArtistControl()
        {
            InitializeComponent();
            _menuFactory = App.Services.GetRequiredService<ContextMenuFactory>();
            _libraryService = App.Services.GetRequiredService<ILibraryService>();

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
