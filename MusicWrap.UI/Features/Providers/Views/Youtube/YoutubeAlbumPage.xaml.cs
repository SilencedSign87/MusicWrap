using MusicWrap.UI.Features.Providers.ViewModels.Youtube;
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

namespace MusicWrap.UI.Features.Providers.Views.Youtube
{
    /// <summary>
    /// Lógica de interacción para YoutubeAlbumPage.xaml
    /// </summary>
    public partial class YoutubeAlbumPage : UserControl
    {
        private readonly YoutubeAlbumViewModel _viewModel;
        public YoutubeAlbumPage(YoutubeAlbumViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            _viewModel = viewModel;
        }

        public Task InitializeAsync(string albumId) => _viewModel.LoadAsync(albumId);
    }
}
