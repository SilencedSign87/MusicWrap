using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Core.Services.Stats;
using MusicWrap.Data.Helpers;
using MusicWrap.UI.Features.Library.Components;
using MusicWrap.UI.Features.Library.ViewModels;
using MusicWrap.UI.Services;

namespace MusicWrap.UI.Features.Stats.ViewModels
{
    public partial class StatsViewModel : ObservableObject
    {
        private readonly PlaybackStatsService _statsService;
        private readonly ILibraryService _libraryService;
        private readonly MusicPlayerService _musicPlayer;
        private readonly IwindowsImageService _imageService;


        public StatsViewModel(PlaybackStatsService statsService, ILibraryService libraryService, MusicPlayerService musicPlayer, IwindowsImageService imageService)
        {
            _statsService = statsService;
            _libraryService = libraryService;
            _musicPlayer = musicPlayer;
            _imageService = imageService;

            _ = LoadResume();
            _ = LoadCurrentHistory();
            _ = LoadTopTracks();
        }

        #region General
        private bool _isAdjustingRange;

        [ObservableProperty] public partial int SelectedTab { get; set; } = 0; // 0: today, 1: week, 2: month, 3: year, 4: custom
        [ObservableProperty] public partial int Columns { get; set; } = 1;
        [ObservableProperty] public partial DateTime Since { get; set; } = DateTime.Today;
        [ObservableProperty] public partial DateTime Until { get; set; } = DateTime.Today.AddDays(1);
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
                _ => (Since, Until)
            };
        }

        [RelayCommand]
        private async Task Reload()
        {
            HistoryCurrentIndex = 0;
            await LoadCurrentHistory();
            await LoadTopTracks();
        }
        [RelayCommand]
        private void PlayTrack(int trackId)
        {
            if (trackId <= 0) return;

            _musicPlayer.AddToNextAndPlay([trackId]);

        }
        partial void OnSinceChanged(DateTime value)
        {
            if (_isAdjustingRange) return;
            if (value < Until) return;
            _isAdjustingRange = true;
            Until = value.AddDays(1);
            _isAdjustingRange = false;

            HistoryCurrentIndex = 0;

            _ = LoadResume();
            _ = LoadCurrentHistory();
            _ = LoadTopTracks();
        }

        partial void OnUntilChanged(DateTime value)
        {
            if (_isAdjustingRange) return;
            if (value > Since) return;

            _isAdjustingRange = true;
            Since = value.AddDays(-1);
            _isAdjustingRange = false;

            HistoryCurrentIndex = 0;

            _ = LoadResume();
            _ = LoadCurrentHistory();
            _ = LoadTopTracks();
        }

        partial void OnSelectedTabChanged(int value)
        {
            HistoryCurrentIndex = 0;

            _ = LoadResume();
            _ = LoadCurrentHistory();
            _ = LoadTopTracks();
        }
        #endregion

        #region Playback Resume
        [ObservableProperty] public partial PlaybackResume Resume { get; set; } = PlaybackResume.Empty();

        private async Task LoadResume()
        {
            if (_isAdjustingRange) return;
            try
            {
                var (since, until) = GetRangeForTab(SelectedTab);
                Resume = await _statsService.GetPlaybackResume(since, until);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading playback resume: {ex.Message}");
                Resume = PlaybackResume.Empty();
            }
        }

        #endregion

        #region Tops
        private const int TopTracksPageSize = 10;
        public ObservableCollection<TrackStatShow> TopTracks { get; } = [];
        public ObservableCollection<ArtistData> TopArtists { get; } = [];
        public ObservableCollection<AlbumData> TopAlbums { get; } = [];

        private async Task LoadTopTracks()
        {
            if (_isAdjustingRange) return;

            try
            {
                var (since, until) = GetRangeForTab(SelectedTab);
                var response = await _statsService.GetTopPlayed(TopTracksPageSize, since, until);

                TopTracks.Clear();
                TopArtists.Clear();
                TopAlbums.Clear();

                foreach (var stat in response.TopTracks)
                {
                    var track = _libraryService.GetTrackById(stat.TrackId);
                    if (track is null) continue;
                    var artistsString = _libraryService.GetArtistNamesForTrack(track.Id);
                    var cover = _libraryService.GetCoverAsset(track.CoverId);
                    TopTracks.Add(new TrackStatShow(
                        Index: stat.Index,
                        TrackId: stat.TrackId,
                        ArtworkPath: cover?.FileName ?? "",
                        Title: track.Title,
                        Artists: artistsString,
                        PlayCount: stat.PlayCount,
                        Seconds: stat.PlayedSeconds
                        ));
                }
                foreach (var item in response.TopArtists)
                {
                    var artist = _libraryService.GetArtistById(item.ArtistId);
                    if (artist is null) continue;
                    var cover = _libraryService.FindCover(artistids: [artist.Id]);
                    TopArtists.Add(new()
                    {
                        Id = artist.Id,
                        Name = _libraryService.GetArtistNameById(artist.Id),
                        Image = cover ?? ""
                    });
                }
                foreach (var item in response.TopAlbums)
                {
                    var album = _libraryService.GetAlbumById(item.AlbumId);
                    if (album is null) continue;
                    var artistNames = _libraryService.GetArtistNamesForAlbum(item.AlbumId);
                    var coverImage = _libraryService.FindCover(albumIds: [album.Id]);
                    TopAlbums.Add(new AlbumData
                    {
                        Id = album.Id,
                        Title = album.Title,
                        ArtistNames = artistNames,
                        Year = album.Year,
                        CoverImage = _imageService.LoadForSize(coverImage, 100)
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading top tracks: {ex.Message}");
                TopTracks.Clear();
                TopArtists.Clear();
                TopAlbums.Clear();
            }
        }

        #endregion

        #region History
        private const int HistoryPageSize = 20;
        private bool _isLoadingHistory = false;
        public ObservableCollection<PlaybackHistoryEntryShow> RecentHistory { get; } = [];
        [ObservableProperty] public partial int HistoryCurrentIndex { get; set; } = 0;
        [ObservableProperty] public partial int HistoryTotalPages { get; set; } = 0;
        private async Task LoadCurrentHistory()
        {
            if (_isAdjustingRange || _isLoadingHistory) return;

            _isLoadingHistory = true;
            try
            {
                var (since, until) = GetRangeForTab(SelectedTab);
                var response = await _statsService.GetRecentHistory(HistoryCurrentIndex, HistoryPageSize, since, until);
                var results = response.Data;

                HistoryTotalPages = response.TotalPages;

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
                        RelativePlayedAt: FormatHelpers.FormatRelativeTime(DateTime.UtcNow - result.PlayedAt)
                        ));

                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error loading history: {ex.Message}");
                RecentHistory.Clear();
            }
            finally
            {
                _isLoadingHistory = false;
            }
        }

        partial void OnHistoryCurrentIndexChanged(int value)
        {
            _ = LoadCurrentHistory();
        }
        #endregion

    }
    #region Models
    public sealed record TrackStatShow(
        int Index,
        int TrackId,
        string ArtworkPath,
        string Title,
        string Artists,
        int PlayCount,
        int Seconds
        );
    public sealed record ArtistStatShow(
        int Index,
        int ArtistId,
        string Name,
        string ImagePath
    );
    public record PlaybackHistoryEntryShow(
        int Index,
        int TrackIndex,
        string ArtworkPath,
        string Title,
        string Artists,
        string Album,
        string RelativePlayedAt
        );
    #endregion
}
