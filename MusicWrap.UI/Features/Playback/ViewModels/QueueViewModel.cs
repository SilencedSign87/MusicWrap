using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.UI.Controls.Models;
using MusicWrap.UI.Services;
using MusicWrap.UI.Shared.Services;
using System.Collections.ObjectModel;
using System.Windows.Media.Imaging;

namespace MusicWrap.UI.Features.Playback.ViewModels
{
    public partial class QueueViewModel : ObservableObject
    {
        public ObservableCollection<int> SelectedQueueIndices { get; } = [];

        [ObservableProperty]
        public partial ObservableCollection<QueueData> QueueItems { get; set; } = [];

        [ObservableProperty]
        public partial bool IsPlayerActive { get; set; } = false;

        private readonly Dictionary<int, BitmapImage?> _albumArtByCoverId = [];

        private const int AlbumArtCacheLimit = 256;
        private readonly LinkedList<int> _albumArtLru = [];
        private readonly Dictionary<int, LinkedListNode<int>> _albumArtNodeByCoverId = [];

        // Services
        private readonly MusicPlayerService _player;
        private readonly ILibraryService _libraryCache;
        private readonly IwindowsImageService _imageService;
        private readonly WindowManagerService _windowManager;


        public QueueViewModel(MusicPlayerService player, ILibraryService libraryCache, IwindowsImageService imageService, WindowManagerService windowmanager)
        {
            _libraryCache = libraryCache;
            _player = player;
            _imageService = imageService;
            _windowManager = windowmanager;

            var currentQueue = _player.GetPlaybackOrder();
            LoadQueueData();

            IsPlayerActive = _player.IsPlaying;
            _player.QueueChanged += _player_QueueChanged;
            _player.PlaybackStateChanged += _player_PlaybackStateChanged;
        }

        private void _player_PlaybackStateChanged(object? sender, ManagedBass.PlaybackState e) => IsPlayerActive = e == ManagedBass.PlaybackState.Playing;

        private void _player_QueueChanged(object? sender, int[] e)
        {
            LoadQueueData();
        }

        private void LoadQueueData()
        {
            var orderedTrackIds = _player.GetPlaybackOrderTracks();
            int current = _player.CurrentIndex; // -1 if no track

            var rowItems = _libraryCache.TrackIdsToTrackRowItems(orderedTrackIds);

            var rows = new List<QueueData>(orderedTrackIds.Length);
            for (int i = 0; i < orderedTrackIds.Length; i++)
            {
                int trackId = orderedTrackIds[i];
                var track = _libraryCache.GetTrackById(trackId);

                var rowItem = rowItems[i];

                rows.Add(new QueueData
                {
                    Index = i,
                    TrackId = trackId,
                    Title = rowItem.Title,
                    ArtistString = rowItem.ArtistNames,
                    DurationString = rowItem.DurationText,
                    AlbumArt = track is null ? null : GetAlbumArt(track.CoverId, rowItem.CoverAssetPath),
                    IsPlaying = i == current,
                });
            }

            QueueItems = [.. rows];
        }
        [RelayCommand]
        private void ClearQueue()
        {
            _player.ClearQueue();
        }
        [RelayCommand]
        private void SaveAsPlaylist()
        {
            var trackIds = _player.GetQueue();

            _windowManager.LaunchNewPlaylistWindow(trackIds);
        }
        [RelayCommand]
        private void PlayIndices(IReadOnlyList<int> indices)
        {
            if (indices.Count == 0) return;
            _player.PlayIndex(indices);
        }
        [RelayCommand]
        private void PlaySelectedQueue()
        {
            if (SelectedQueueIndices.Count == 0) return;
            _player.PlayIndex(SelectedQueueIndices);
        }
        [RelayCommand]
        private void PlayNextSelected()
        {
            if (SelectedQueueIndices.Count == 0) return;
            _player.AddIndicesToNext(SelectedQueueIndices);
        }
        [RelayCommand]
        private void MoveSelectedQueueToLast()
        {
            if (SelectedQueueIndices.Count == 0) return;
            var indices = SelectedQueueIndices.OrderBy(i => i).ToList();
            _player.ReorderQueue(indices, _player.QueueCount);
        }
        [RelayCommand]
        private void RemoveSelectedQueue()
        {
            if (SelectedQueueIndices.Count == 0) return;
            _player.RemoveFromQueue(SelectedQueueIndices);
        }
        [RelayCommand]
        private void ReorderTrack(TrackReorderRequest request)
        {
            _player.ReorderTrackById(request.SourceTrackId, request.TargetTrackId, request.PlaceAfterTarget);
        }

        [RelayCommand]
        private void ActivateTrack(int trackID)
        {
            _player.PlayTrack(trackID);
        }
        private BitmapImage? GetAlbumArt(int coverId, string? coverPath)
        {
            if (coverId == 0) return _imageService.GetDefaultImage(42);

            if (_albumArtByCoverId.TryGetValue(coverId, out var cachedImage))
            {
                TouchAlbumArt(coverId);
                return cachedImage;
            }

            var img = _imageService.LoadForSize(coverPath, 42);
            _albumArtByCoverId[coverId] = img;
            TouchAlbumArt(coverId);
            TrimAlbumArtCache();

            return img;
        }
        private void TouchAlbumArt(int coverId)
        {
            if (_albumArtNodeByCoverId.TryGetValue(coverId, out var node))
            {
                _albumArtLru.Remove(node);
                _albumArtLru.AddLast(node);
                return;
            }

            var newNode = new LinkedListNode<int>(coverId);
            _albumArtLru.AddLast(newNode);
            _albumArtNodeByCoverId[coverId] = newNode;
        }

        private void TrimAlbumArtCache()
        {
            while (_albumArtByCoverId.Count > AlbumArtCacheLimit)
            {
                var oldest = _albumArtLru.First;
                if (oldest == null)
                    break;

                int coverId = oldest.Value;
                _albumArtLru.RemoveFirst();
                _albumArtNodeByCoverId.Remove(coverId);
                _albumArtByCoverId.Remove(coverId);
            }
        }
    }

    public partial class QueueData : ObservableObject
    {
        [ObservableProperty]
        public partial int Index { get; set; }

        [ObservableProperty]
        public partial int TrackId { get; set; }

        [ObservableProperty]
        public partial BitmapImage? AlbumArt { get; set; }

        [ObservableProperty]
        public partial string Title { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string ArtistString { get; set; } = string.Empty;

        [ObservableProperty]
        public partial string DurationString { get; set; } = "0:00";

        [ObservableProperty]
        public partial bool IsPlaying { get; set; } = false;
    }
}



