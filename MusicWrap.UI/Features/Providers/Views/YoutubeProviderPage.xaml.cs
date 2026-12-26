using Microsoft.Extensions.DependencyInjection;
using MusicWrap.UI.Features.Providers.ViewModels;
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
            HomeRequested?.Invoke(this, EventArgs.Empty);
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



