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
    public partial class YoutubePlaylistPage : UserControl
    {
        private readonly YoutubePlaylistViewModel _viewModel;
        public YoutubePlaylistPage(YoutubePlaylistViewModel viewModel)
        {
            InitializeComponent();
            _viewModel = viewModel;
            DataContext = viewModel;
        }

        public Task InitializeAsync(string playlistId) => _viewModel.LoadAsync(playlistId);
    }
}
