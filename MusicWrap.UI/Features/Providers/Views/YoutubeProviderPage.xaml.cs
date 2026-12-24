using MusicWrap.Core.Services.Search;
using MusicWrap.UI.Features.Providers.ViewModels;
using MusicWrap.UI.Shared.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MusicWrap.UI.Features.Providers.Views
{
    /// <summary>
    /// Lógica de interacción para YoutubeProviderPage.xaml
    /// </summary>
    public partial class YoutubeProviderPage : UserControl
    {

        public event EventHandler? HomeRequested;

        public YoutubeProviderPage()
        {
            InitializeComponent();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            HomeRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}



