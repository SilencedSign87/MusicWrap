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
        [ObservableProperty] private List<int> selectedTrackIds = [];

        [ObservableProperty]
        private ObservableCollection<QueueData> queueDataList = [];

        private Dictionary<int, BitmapImage?> _albumArtByCoverId = [];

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
            QueueDataList = [];

            var currentQueue = _player.GetPlaybackOrder();
            LoadQueueData();

            _player.QueueChanged += _player_QueueChanged;
        }

        private void _player_QueueChanged(object? sender, int[] e)
        {
            LoadQueueData();
        }

        private void LoadQueueData()
        {
            var orderedTrackIds = _player.GetPlaybackOrderTracks();

            var validTracks = orderedTrackIds
                .Where(id => _libraryCache.GetTrackById(id) is not null)
                .ToArray();
            var rowItems = _libraryCache.TrackIdsToTrackRowItems(validTracks);

            int currentPlaybackIndex = _player.CurrentplaybackIndex;

            while (QueueDataList.Count > rowItems.Count)
                QueueDataList.RemoveAt(QueueDataList.Count - 1);

            for (int i = 0; i < rowItems.Count; i++)
            {
                var rowItem = rowItems[i];
                var track = _libraryCache.GetTrackById(rowItem.Id);
                if (track is null) continue;

                QueueData row;
                if (i < QueueDataList.Count)
                {
                    row = QueueDataList[i];
                }
                else
                {
                    row = new QueueData();
                    QueueDataList.Add(row);
                }

                if (row.TrackId != rowItem.Id)
                {
                    row.TrackId = rowItem.Id;
                    row.Title = rowItem.Title;
                    row.ArtistString = rowItem.ArtistNames;
                    row.DurationString = rowItem.DurationText;
                    row.AlbumArt = GetAlbumArt(track.CoverId, rowItem.CoverAssetPath);
                }

                row.IsPlaying = (i == currentPlaybackIndex);
            }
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



