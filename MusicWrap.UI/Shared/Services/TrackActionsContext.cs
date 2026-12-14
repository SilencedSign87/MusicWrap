using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.UI.Shared.Services;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace MusicWrap.UI.Services
{
    public sealed class TrackActionService
    {
        private readonly MusicPlayerService _musicPlayerService;
        private readonly ILibraryService _libraryService;
        private readonly WindowManagerService _windowManager;

        public TrackActionService(MusicPlayerService musicPlayerService, WindowManagerService windowManager, ILibraryService libraryService)
        {
            _musicPlayerService = musicPlayerService;
            _windowManager = windowManager;
            _libraryService = libraryService;
        }

        public void PlayNow(IReadOnlyList<int> selectedTrackIds)
        {
            if (selectedTrackIds.Count == 0) return;
            _musicPlayerService.SetQueue(selectedTrackIds.ToList());
            _musicPlayerService.PlayTrack(selectedTrackIds[0]);
        }

        public void PlayNext(IReadOnlyList<int> selectedTrackIds)
        {
            _musicPlayerService.AddToNextInQueue(selectedTrackIds);
        }

        public void AddToQueue(IReadOnlyList<int> selectedTrackIds)
        {
            _musicPlayerService.AddToQueue(selectedTrackIds);
        }

        //public void PlayNowInQueue(IReadOnlyList<int> selectedTrackIds)
        //{
        //    if (selectedTrackIds.Count == 0) return;
        //    var indices = _musicPlayerService.GetPlaybackIndices(selectedTrackIds);
        //    _musicPlayerService.PlayIndex(indices);

        //}

        //public void RemoveFromQueue(IReadOnlyList<int> selectedTrackIds)
        //{
        //    if (selectedTrackIds.Count == 0) return;
        //    var indices = _musicPlayerService.GetPlaybackIndices(selectedTrackIds);
        //    if (indices.Length == 0) return;
        //    _musicPlayerService.RemoveFromQueue(indices);
        //}

        //public void MoveToLastInQueue(IReadOnlyList<int> selectedIds)
        //{
        //    if (selectedIds.Count == 0) return;
        //    var indices = _musicPlayerService.GetPlaybackIndices(selectedIds);
        //    if (indices.Length == 0) return;
        //    _musicPlayerService.ReorderQueue(indices, _musicPlayerService.QueueCount);
        //}

        // Queue-specific behavior: move selected items to play right after current track.
        //public void PlayNextInQueue(IReadOnlyList<int> selectedTrackIds)
        //{
        //    if (selectedTrackIds.Count == 0) return;
        //    var indices = _musicPlayerService.GetPlaybackIndices(selectedTrackIds);
        //    _musicPlayerService.AddIndicesToNext(indices);
        //}
        public void RemoveFromLibrary(IReadOnlyList<int> selectedTrackIds)
        {
            if (selectedTrackIds.Count == 0) return;

            var result = MessageBox.Show($"Are you sure you want to remove this track from the library? This will not touch your files.", "Confirm Removal", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;

            _libraryService.RemoveTracks(selectedTrackIds);
        }
        public void ShowTrackInformationDialog(IReadOnlyList<int> selectedTrackIds, int initialTab = 0)
        {
            if (selectedTrackIds.Count == 0)
            {
                return;
            }
            _windowManager.LaunchInformationWindow(selectedTrackIds, initialTab);
        }
        public void ShowInFileExplorer(IReadOnlyList<int> selectedTrackIds)
        {
            if (selectedTrackIds.Count == 0) return;

            var folders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var tracks = _libraryService.GetTrackById(selectedTrackIds);

            foreach (var track in tracks)
            {
                if (!string.IsNullOrEmpty(track.Path) && File.Exists(track.Path))
                {
                    var dir = Path.GetDirectoryName(track.Path);
                    if (dir != null && !folders.ContainsKey(dir))
                        folders[dir] = track.Path;
                }
            }

            foreach (var filePath in folders.Values)
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"")
                {
                    UseShellExecute = true
                });
            }

        }
    }
}


