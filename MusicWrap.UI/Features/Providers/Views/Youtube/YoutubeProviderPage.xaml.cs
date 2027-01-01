using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.YoutubeMusic.Models;
using MusicWrap.UI.Features.Providers.ViewModels;
using MusicWrap.UI.Features.Providers.Views.Youtube;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Features.Providers.Views
{
    public partial class YoutubeProviderPage : UserControl, IDisposable
    {
        private bool _disposed = false;
        private readonly IServiceScopeFactory _scopeFactory;
        private IServiceScope? _scope;


        // history stack for navigation
        private readonly Stack<UIElement> _navigationStack = new Stack<UIElement>();

        public event EventHandler? HomeRequested;

        public YoutubeProviderPage(IServiceScopeFactory scopeFactory)
        {
            _scopeFactory = scopeFactory;
            CreateNewScope();

            InitializeComponent();

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_scope is not null) return;

            CreateNewScope();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (_navigationStack.Count > 0)
            {
                _navigationStack.Pop();
                if (_navigationStack.Count > 0)
                {
                    SelectedResultPresenter.Content = _navigationStack.Peek();
                }
                else
                {
                    SelectedResultPresenter.Content = null;
                    SelectedResultPresenter.Visibility = Visibility.Collapsed;
                    SearchResultsSection.Visibility = Visibility.Visible;
                }
            }
            else
            {
                HomeRequested?.Invoke(this, EventArgs.Empty);
            }
        }
        private void CreateNewScope()
        {
            _scope?.Dispose();
            _scope = _scopeFactory.CreateScope();
            DataContext = _scope.ServiceProvider.GetRequiredService<YoutubeIndexViewModel>();
        }
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            DataContext = null;
            _scope?.Dispose();
        }

        private async void OnResultPageClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.DataContext is SearchItem searchResult)
            {
                await NavigateToResultPageAsync(searchResult);
            }
        }

        private async Task NavigateToResultPageAsync(SearchItem searchResult)
        {
            var provider = _scope?.ServiceProvider;
            if (provider is null) return;

            switch (searchResult)
            {
                case Artist artist:
                    var artistView = provider.GetRequiredService<YoutubeArtistPage>();
                    _navigationStack.Push(artistView);

                    SelectedResultPresenter.Content = artistView;
                    SelectedResultPresenter.Visibility = Visibility.Visible;
                    SearchResultsSection.Visibility = Visibility.Collapsed;

                    await artistView.InitializeAsync(artist.Id);
                    break;
                case Album album:
                    var albumView = provider.GetRequiredService<YoutubeAlbumPage>();
                    _navigationStack.Push(albumView);

                    SelectedResultPresenter.Content = albumView;
                    SelectedResultPresenter.Visibility = Visibility.Visible;
                    SearchResultsSection.Visibility = Visibility.Collapsed;

                    await albumView.InitializeAsync(album.Id);
                    break;
                default:
                    break;
            }
        }
    }
}



