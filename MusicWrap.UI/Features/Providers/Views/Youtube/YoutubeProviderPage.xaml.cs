using Microsoft.Extensions.DependencyInjection;
using MusicWrap.UI.Features.Providers.ViewModels;
using MusicWrap.UI.Features.Providers.Views.Youtube;
using System.Windows;
using System.Windows.Controls;
using YouTubeMusicAPI.Models.Search;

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
            if (sender is Button button && button.DataContext is SearchResult searchResult)
            {
                await NavigateToResultPageAsync(searchResult);
            }
        }

        private async Task NavigateToResultPageAsync(SearchResult searchResult)
        {
            var provider = _scope?.ServiceProvider;
            if (provider is null) return;

            switch (searchResult)
            {
                case ArtistSearchResult artist:
                    var view = provider.GetRequiredService<YoutubeArtistPage>();
                    _navigationStack.Push(view);
                    
                    SelectedResultPresenter.Content = view;
                    SelectedResultPresenter.Visibility = Visibility.Visible;
                    SearchResultsSection.Visibility = Visibility.Collapsed;

                    await view.InitializeAsync(artist);
                    break;

                default:
                    break;
            }
        }
    }

    public class SearchItemTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? TrackTemplate { get; set; }
        public DataTemplate? ArtistTemplate { get; set; }
        public DataTemplate? AlbumTemplate { get; set; }
        public DataTemplate? VideoTemplate { get; set; }
        public DataTemplate? PlaylistTemplate { get; set; }

        public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
        {
            SongSearchResult => TrackTemplate,
            ArtistSearchResult => ArtistTemplate,
            AlbumSearchResult => AlbumTemplate,
            VideoSearchResult => VideoTemplate,
            CommunityPlaylistSearchResult => PlaylistTemplate,
            _ => null
        };
    }
}



