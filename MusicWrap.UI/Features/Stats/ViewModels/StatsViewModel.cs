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

        private (DateTime since, DateTime until) GetRangeForTab(int tab)
        {
            var today = DateTime.Today;

            return tab switch
            {
                // Today: 00:00 - 23:59:59.9999999
                0 => (
                    today,
                    today.AddDays(1).AddTicks(-1)
                ),

                // Week: sunday 00:00 - Saturday 23:59:59.9999999
                1 => (
                    today.AddDays(-(int)today.DayOfWeek),
                    today.AddDays(7 - (int)today.DayOfWeek).AddTicks(-1)
                ),

                // Month: 1st day of month 00:00 - last day of month 23:59:59.9999999
                2 => (
                    new DateTime(today.Year, today.Month, 1),
                    new DateTime(today.Year, today.Month, 1)
                        .AddMonths(1).AddTicks(-1)
                ),

                // year: 1st Jan 00:00 - 31st Dec 23:59:59.9999999
                3 => (
                    new DateTime(today.Year, 1, 1),
                    new DateTime(today.Year + 1, 1, 1).AddTicks(-1)
                ),

                // Personalizado
                _ => (Since, Until)
            };
        }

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

            _ = LoadCurrent();
        }

        partial void OnUntilChanged(DateTime value)
        {
            if (_isAdjustingRange) return;
            if (value > Since) return;

            _isAdjustingRange = true;
            Since = value.AddDays(-1);
            _isAdjustingRange = false;

            _ = LoadCurrent();
        }

        partial void OnSelectedTabChanged(int value)
        {
            _ = LoadCurrent();
        }
        #endregion

        #region Internal
        private async Task LoadCurrent()
        {
            if (_isAdjustingRange) return;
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
