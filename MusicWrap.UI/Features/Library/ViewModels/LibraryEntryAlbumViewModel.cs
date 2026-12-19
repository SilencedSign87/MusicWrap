using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MusicWrap.Core.Services.Contracts;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Library.Models;
using MusicWrap.Core.Services.Search;
using MusicWrap.Data.Helpers;
using MusicWrap.UI.Features.Library.Services;
using MusicWrap.UI.Services;

namespace MusicWrap.UI.Features.Library.ViewModels
{
    public partial class LibraryEntryAlbumViewModel : ObservableObject, IDisposable
    {
        private readonly ILibraryService _libraryService;
        private readonly IwindowsImageService _imageService;
        private readonly SearchService _searchService;
        private readonly LibraryWorkspace _workspace;

        // Props
        public ObservableCollection<AlbumData> Albums { get; } = [];
        [ObservableProperty] public partial AlbumData? SelectedAlbum { get; set; } = null;

        [ObservableProperty] public partial AlbumTracksViewModel? ExpandedTracks { get; set; } = null;

        public string? ExpandedImagePath => SelectedAlbum?.ImagePath;
        public string ExpandedDominantColor => SelectedAlbum?.DominantColor ?? CommonColors.DominantColorFallback;
        public string ExpandedForegroundColor => SelectedAlbum?.ForegroundColor ?? CommonColors.ForegroundOnFallback;


        // internal state
        private bool _isHibernating = true;
        private List<AlbumData> _rawAlbums = [];
        private List<AlbumData> _sortedAlbums = [];

        private CancellationTokenSource? _imageCTS;

        private const int IMAGE_BATCH = 5;
        private bool _isDisposed;

        public LibraryWorkspace Workspace => _workspace;
        public ILibraryService LibraryService => _libraryService;
        public LibraryEntryAlbumViewModel(
            ILibraryService cacheService,
            IwindowsImageService imageService,
            SearchService searchService,
            LibraryWorkspace workspace
            )
        {
            _libraryService = cacheService;
            _imageService = imageService;
            _searchService = searchService;
            _workspace = workspace;

            _searchService.SearchSubmitted += OnSearchSubmitted;
            _workspace.PropertyChanged += OnWorkspaceChanged;
        }

        private void OnWorkspaceChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(LibraryWorkspace.SelectedEntry):
                case nameof(LibraryWorkspace.SelectedTab):
                    SyncWithWorkspace();
                    break;
                case nameof(LibraryWorkspace.TrackSortMode):
                case nameof(LibraryWorkspace.SortAscending):
                    if (!_isHibernating) Reshuffle();
                    break;
            }
        }

        #region Public
        public void CollapseAlbum() => SelectedAlbum = null;
        #endregion
        
        #region Partial functions
        partial void OnSelectedAlbumChanged(AlbumData? value)
        {
            DisposeExpandedTracks();
            if (value is not null)
                ExpandedTracks = CreateTracksViewModel(value.Id);

            OnPropertyChanged(nameof(ExpandedImagePath));
            OnPropertyChanged(nameof(ExpandedDominantColor));
            OnPropertyChanged(nameof(ExpandedForegroundColor));
        }


        #endregion

        #region Internal
        private AlbumTracksViewModel CreateTracksViewModel(int albumId)
        {
            int[]? filteredTracks = null;
            var entry = _workspace.SelectedEntry;
            if (entry is not null)
            {
                filteredTracks = _libraryService.GetTrackIdsForEntryAlbum(entry, albumId, useSearchQuery: true);
            }
            return new AlbumTracksViewModel(
                _libraryService,
                albumId,
                filteredTracks);
        }
        private void SyncWithWorkspace()
        {
            bool isActive = _workspace.SelectedTab?.Key == LibraryDetailTabKey.Albums && _workspace.SelectedEntry is not null;
            if (isActive)
            {
                _isHibernating = false;
                ReloadFromEntry();
            }
            else
            {
                Hibernate();
            }
        }
        private void OnSearchSubmitted(object? sender, string e)
        {
            if (_isHibernating) return;
            ReloadFromEntry();
        }
        private void ReloadFromEntry()
        {
            var entry = _workspace.SelectedEntry;

            if (_isHibernating || entry is null) return;

            CancelImageLoading();

            var fresh = _libraryService
               .GetAlbumsForEntry(entry, useSearchQuery: true)
               .Select(MapToAlbumData)
               .ToList();

            _rawAlbums = fresh;
            Reshuffle();
            StartImageLoading(_sortedAlbums);
        }
        private void Reshuffle()
        {
            if (_isHibernating) return;
            _sortedAlbums = ApplySort(_rawAlbums);
            SyncAlbums();
        }
        private void SyncAlbums()
        {
            var selectedId = SelectedAlbum?.Id;

            Albums.Clear();
            foreach (var album in _sortedAlbums)
                Albums.Add(album);

            if (selectedId is { } id)
                SelectedAlbum = Albums.FirstOrDefault(a => a.Id == id);
        }
      
        private void DisposeExpandedTracks()
        {
            ExpandedTracks?.Dispose();
            ExpandedTracks = null;
        }
        private void CancelImageLoading()
        {
            _imageCTS?.Cancel();
            _imageCTS?.Dispose();
            _imageCTS = null;
        }
        private void StartImageLoading(List<AlbumData> albums)
        {
            var cts = new CancellationTokenSource();
            _imageCTS = cts;
            var pending = albums.Where(a => a.ImagePath is not null && a.CoverImage is null).ToList();
            if (pending.Count > 0)
                _ = LoadCoverImagesAsync(pending, cts.Token);
        }
        private List<AlbumData> ApplySort(List<AlbumData> source)
        {
            var sortMode = _workspace.TrackSortMode;
            var ascending = _workspace.SortAscending;
            IEnumerable<AlbumData> sorted;

            switch (sortMode)
            {
                case TrackSortMode.Title:
                    sorted = ascending
                            ? source
                                .OrderBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
                                .ThenBy(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                                .ThenBy(s => s.Year)
                            : source
                                .OrderByDescending(s => s.Title, StringComparer.OrdinalIgnoreCase)
                                .ThenByDescending(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                                .ThenByDescending(s => s.Year);
                    break;
                case TrackSortMode.ArtistName:
                    sorted = ascending
                        ? source
                            .OrderBy(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(s => s.Year)
                        : source
                            .OrderByDescending(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                            .ThenByDescending(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenByDescending(s => s.Year);

                    break;
                case TrackSortMode.Year:
                default:
                    sorted = ascending
                        ? source
                            .OrderBy(s => s.Year)
                            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                        : source
                            .OrderByDescending(s => s.Year)
                            .ThenByDescending(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenByDescending(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase);

                    break;
                case TrackSortMode.Duration:
                    sorted = ascending
                        ? source
                            .OrderBy(s => _libraryService.GetAlbumDuration(s.Id))
                            .ThenBy(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                            .ThenBy(s => s.Year)
                        : source
                            .OrderByDescending(s => _libraryService.GetAlbumDuration(s.Id))
                            .ThenByDescending(s => s.Title, StringComparer.OrdinalIgnoreCase)
                            .ThenByDescending(s => s.ArtistNames, StringComparer.OrdinalIgnoreCase)
                            .ThenByDescending(s => s.Year);
                    break;
            }

            return [.. sorted];
        }
        private AlbumData MapToAlbumData(AlbumSummary album) => new()
        {

            Id = album.Id,
            Title = album.Title,
            Year = album.Year,
            ArtistNames = album.ArtistNames,
            ImagePath = album.ImagePath,
            CoverImage = null,
            DominantColor = album.DominantColorHex,
            ForegroundColor = album.ForegroundColorHex,
            HighlightColor = album.HighlightColorHex,
            HighlightForeground = album.HighlightForegroundHex
        };

        private async Task LoadCoverImagesAsync(List<AlbumData> albums, CancellationToken ct)
        {
            foreach (var batch in albums.Chunk(IMAGE_BATCH))
            {
                ct.ThrowIfCancellationRequested();

                using var sem = new SemaphoreSlim(3);

                var tasks = batch.Select(async album =>
                {
                    await sem.WaitAsync(ct).ConfigureAwait(false);

                    try
                    {
                        if (ct.IsCancellationRequested) return;

                        var bmp = await _imageService.LoadAsync(
                            album.ImagePath,
                            ImageVariant.Medium,
                            150,
                            ct
                            );

                        if (bmp is not null && !ct.IsCancellationRequested)
                        {
                            album.CoverImage = bmp;
                        }
                    }
                    catch (OperationCanceledException) { }
                    finally
                    {
                        sem.Release();
                    }
                });

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
        }

        private void Hibernate()
        {
            _isHibernating = true;
            CancelImageLoading();
            _rawAlbums.Clear();
            _sortedAlbums.Clear();
        }
        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;
            _workspace.PropertyChanged -= OnWorkspaceChanged;
            _searchService.SearchSubmitted -= OnSearchSubmitted;
            CancelImageLoading();
        }
        #endregion

    }
}

