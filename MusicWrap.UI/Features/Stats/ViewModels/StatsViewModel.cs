using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Core.Services.Stats;
using MusicWrap.Data.Helpers;
using System.Collections.ObjectModel;
using System.Diagnostics;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace MusicWrap.UI.Features.Stats.ViewModels
{
    public partial class StatsViewModel : ObservableObject
    {
        private readonly PlaybackStatsService _statsService;
        private readonly ILibraryService _libraryService;
        private readonly MusicPlayerService _musicPlayer;

        private bool _isAdjustingRange;

        [ObservableProperty] public partial int SelectedTab { get; set; } = 0; // 0: today, 1: week, 2: month, 3: year, 4: custom
        [ObservableProperty] public partial int Columns { get; set; } = 1;
        [ObservableProperty] public partial DateTime Since { get; set; } = DateTime.Today;
        [ObservableProperty] public partial DateTime Until { get; set; } = DateTime.Today.AddDays(1);

        public ObservableCollection<PlaybackHistoryEntryShow> RecentHistory { get; } = [];

        public StatsViewModel(PlaybackStatsService statsService, ILibraryService libraryService, MusicPlayerService musicPlayer)
        {
            _statsService = statsService;
            _libraryService = libraryService;
            _musicPlayer = musicPlayer;

            _ = LoadCurrent();
        }

        private (DateTime since, DateTime until) GetRangeForTab(int tab) => tab switch
        {
            0 => (DateTime.Today.AddDays(-1).AddTicks(-1), DateTime.Today),
            1 => (DateTime.Today.AddDays(-7).AddTicks(-1), DateTime.Today),
            2 => (DateTime.Today.AddMonths(-1).AddTicks(-1), DateTime.Today),
            3 => (DateTime.Today.AddYears(-1).AddTicks(-1), DateTime.Today),
            _ => (Since, Until)   // tab 4 (time machine)
        };

        #region RelayCommands
        [RelayCommand]
        private async Task Reload()
        {
            await LoadCurrent();
        }
        [RelayCommand]
        private void PlayTrack(PlaybackHistoryEntryShow? selected)
        {
            if (selected is null) return;

            _musicPlayer.AddToNextAndPlay([selected.TrackIndex]);

        }
        #endregion

        #region Partials
        partial void OnSinceChanged(DateTime value)
        {
            if (_isAdjustingRange) return;
            if (value < Until) return;
            _isAdjustingRange = true;
            Until = value.AddDays(1);
            _isAdjustingRange = false;
        }

        partial void OnUntilChanged(DateTime value)
        {
            if (_isAdjustingRange) return;
            if (value > Since) return;

            _isAdjustingRange = true;
            Since = value.AddDays(-1);
            _isAdjustingRange = false;
        }

        #endregion

        #region Internal
        private async Task LoadCurrent()
        {
            try
            {
                var (since, until) = GetRangeForTab(SelectedTab);
                var results = await _statsService.GetRecentHistory(0, 20, since, until);
                RecentHistory.Clear();
                foreach (var result in results)
                {
                    var track = _libraryService.GetTrackById(result.TrackId);
                    if (track is null) continue;
                    var album = _libraryService.GetAlbumById(track.AlbumId);
                    var artistsString = _libraryService.GetArtistNamesForTrack(track.Id);
                    var cover = _libraryService.GetCoverAsset(track.CoverId);

                    RecentHistory.Add(new PlaybackHistoryEntryShow(
                        Index: result.Index,
                        TrackIndex: result.TrackId,
                        ArtworkPath: cover?.FileName ?? "",
                        Title: track.Title,
                        Artists: artistsString,
                        Album: album?.Title ?? "",
                        FormattedDuration: FormatHelpers.FormatDuration(track.Duration),
                        RelativePlayedAt: FormatHelpers.FormatRelativeTime(DateTime.UtcNow - result.PlayedAt)
                        ));

                }
            }
            catch
            {
                Debug.WriteLine("Error loading stats");
                RecentHistory.Clear();
            }

        }
        #endregion

    }

    public record PlaybackHistoryEntryShow(
        int Index,
        int TrackIndex,
        string ArtworkPath,
        string Title,
        string Artists,
        string Album,
        string FormattedDuration,
        string RelativePlayedAt
        );

}
