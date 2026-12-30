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
using YouTubeMusicAPI.Models.Search;

namespace MusicWrap.UI.Features.Providers.Views.Youtube
{
    /// <summary>
    /// Lógica de interacción para YoutubeArtistPage.xaml
    /// </summary>
    public partial class YoutubeArtistPage : UserControl
    {
        public YoutubeArtistViewModel ViewModel { get; }

        public YoutubeArtistPage(YoutubeArtistViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
            ViewModel = viewModel;
        }

        public Task InitializeAsync(ArtistSearchResult artist) => ViewModel.LoadAsync(artist);

        private void OnMoreInfoClick(object sender, RoutedEventArgs e)
        {

        }
    }
}
