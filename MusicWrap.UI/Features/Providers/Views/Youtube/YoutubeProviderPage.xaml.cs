using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.UI.Features.Providers.Models;
using MusicWrap.UI.Features.Providers.ViewModels;
using MusicWrap.UI.Features.Providers.Views.Youtube;
using System.Windows;
using System.Windows.Controls;
using Windows.Web.AtomPub;

namespace MusicWrap.UI.Features.Providers.Views
{
    public partial class YoutubeProviderPage : UserControl, IDisposable
    {
        private bool _disposed = false;
        private readonly IServiceScopeFactory _scopeFactory;
        private YoutubeWorkspace? _workspace;
        private IServiceScope? _scope;

        private const string BackIcon = "\uE72B";
        private const string CloseIcon = "\uE711";


        private readonly Stack<UIElement> _navigationStack = new Stack<UIElement>();

        public event EventHandler? HomeRequested;

        public YoutubeProviderPage(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;

            InitializeComponent();
            UpdateBackButton();

            CreateNewScope();
        }

        private void UpdateBackButton()
        {
            bool canGoBack = _navigationStack.Count > 0;
            BackButton.Icon = canGoBack ? BackIcon : CloseIcon;
            BackButton.ToolTip = canGoBack ? "Back" : "Back to services";
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_navigationStack.Count == 0)
            {
                HomeRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            _navigationStack.Pop();
            if (_navigationStack.Count == 0)
            {
                ResetToSearch();
            }
            else
            {
                SelectedResultPresenter.Content = _navigationStack.Peek();
            }

            UpdateBackButton();
        }

        private void CreateNewScope()
        {
            if (_workspace is not null)
                _workspace.NavigationRequested -= OnNavigationRequested;
            _scope?.Dispose();

            _scope = _scopeFactory.CreateScope();
            _workspace = _scope.ServiceProvider.GetRequiredService<YoutubeWorkspace>();
            _workspace.NavigationRequested += OnNavigationRequested;

            DataContext = _scope.ServiceProvider.GetRequiredService<YoutubeIndexViewModel>();
        }

        private async void OnNavigationRequested(object? sender, YoutubeNavigation nav)
        {
            if (_disposed || _scope is null) return;

            try
            {
                switch (nav.Page)
                {
                    case YoutubePageType.Search:
                        ResetToSearch();
                        break;
                    case YoutubePageType.Artist when !string.IsNullOrWhiteSpace(nav.Id):
                        var artistView = _scope.ServiceProvider.GetRequiredService<YoutubeArtistPage>();
                        ShowPage(artistView);
                        await artistView.InitializeAsync(nav.Id);
                        break;
                    case YoutubePageType.Album when !string.IsNullOrWhiteSpace(nav.Id):
                        var albumView = _scope.ServiceProvider.GetRequiredService<YoutubeAlbumPage>();
                        ShowPage(albumView);
                        await albumView.InitializeAsync(nav.Id);
                        break;
                    case YoutubePageType.Playlist when !string.IsNullOrWhiteSpace(nav.Id):
                        var playlistView = _scope.ServiceProvider.GetRequiredService<YoutubePlaylistPage>();
                        ShowPage(playlistView);
                        await playlistView.InitializeAsync(nav.Id);
                        break;
                }
            }
            catch (Exception ex)
            {

            }
        }

        private void ShowPage(UIElement view)
        {
            _navigationStack.Push(view);
            SelectedResultPresenter.Content = view;
            SelectedResultPresenter.Visibility = Visibility.Visible;
            SearchResultsSection.Visibility = Visibility.Collapsed;

            UpdateBackButton();
        }

        private void ResetToSearch()
        {
            _navigationStack.Clear();
            SelectedResultPresenter.Content = null;
            SelectedResultPresenter.Visibility = Visibility.Collapsed;
            SearchResultsSection.Visibility = Visibility.Visible;

            UpdateBackButton();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _workspace?.NavigationRequested -= OnNavigationRequested;
            _navigationStack.Clear();
            SelectedResultPresenter.Content = null;
            DataContext = null;
            _scope?.Dispose();
            _workspace = null;
        }

        private async void OnResultPageClick(object sender, RoutedEventArgs e)
        {
            if (sender is not Button { DataContext: SearchItem item }) return;

            switch (item)
            {
                case Artist artist:
                    _workspace?.Navigate(YoutubePageType.Artist, artist.Id);
                    break;
                case Album album:
                    _workspace?.Navigate(YoutubePageType.Album, album.Id);
                    break;
                case MusicWrap.Core.Services.YoutubeMusic.Models.Playlist playlist:
                    _workspace?.Navigate(YoutubePageType.Playlist, playlist.Id);
                    break;
            }
        }

        private void Button_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is not Button button || button.DataContext is not SearchItem track) return;

            button.ContextMenu = YoutubeModelsContextMenuFactory.CreateFor(track, _workspace!);
            button.ContextMenu.IsOpen = true;

            e.Handled = true;
        }
    }
}



