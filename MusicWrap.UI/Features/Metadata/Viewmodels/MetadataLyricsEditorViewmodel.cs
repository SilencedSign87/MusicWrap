using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Lyrics;
using MusicWrap.Data.Library.Models;
using MusicWrap.UI.Features.Metadata.Services;
using MusicWrap.UI.ViewModels;

using lyricsModel = MusicWrap.Data.Library.Models.Lyrics;

namespace MusicWrap.UI.Features.Metadata.Viewmodels
{
    public partial class MetadataLyricsEditorViewmodel : ObservableObject, IMetadataEditorTabViewmodel
    {
        private readonly LyricsProviderService _lyricsService;
        private readonly MetadataEditorWorkspace _workspace;
        private readonly LyricsWebSearchService _lyricsWebSearchService;

        public List<LyricsOrigin> Origins => [.. Enum.GetValues<LyricsOrigin>()];


        // State
        [ObservableProperty] public partial bool IsLoading { get; set; } = false;
        public ObservableCollection<LyricsEntryViewModel> CurrentLyrics { get; } = [];
        [ObservableProperty] public partial bool HasMultipleValues { get; set; } = false;


        // tokens
        private CancellationTokenSource? loadingCTS;

        // flags
        public bool HasChanges => CurrentLyrics.Any(v => v.HasChanged);

        public MetadataLyricsEditorViewmodel(MetadataEditorWorkspace workspace, LyricsProviderService lyricsProvider, LyricsWebSearchService lyricsWebSearchService)
        {
            _workspace = workspace;
            _lyricsService = lyricsProvider;
            _lyricsWebSearchService = lyricsWebSearchService;

            CurrentLyrics.CollectionChanged += (_, e) =>
            {
                if (e.OldItems is not null)
                    foreach (LyricsEntryViewModel old in e.OldItems)
                        old.PropertyChanged -= OnEntryChanged;

                if (e.NewItems is not null)
                    foreach (LyricsEntryViewModel added in e.NewItems)
                        added.PropertyChanged += OnEntryChanged;

                RaiseHasChangesChanged();
            };
        }

        public void Load()
        {
            CurrentLyrics.Clear();
            HasMultipleValues = false;

            // TrackId -> List<Lyrics>
            Dictionary<int, List<lyricsModel>> lyricsByTrackId = [];

            foreach (var trackId in _workspace.TrackIds)
            {
                var lyrics = _lyricsService.LoadLyricsByTrackIdWithEmbedded(trackId).ToList();
                lyricsByTrackId[trackId] = lyrics;
            }

            // Check if all tracks have the same lyrics
            var (hasMultipleValues, flattenedLyrics) = ValidateAndFlatten(lyricsByTrackId);
            if (hasMultipleValues)
            {
                HasMultipleValues = true;
            }
            else
            {
                HasMultipleValues = false;
                var perTrack = _workspace.TrackIds
                    .Select(id => (TrackId: id, Lyrics: lyricsByTrackId[id]))
                    .ToList();

                BuildLyrics(flattenedLyrics, perTrack);
            }
        }

        private void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(LyricsEntryViewModel.HasChanged))
                RaiseHasChangesChanged();
        }

        private void RaiseHasChangesChanged()
        {
            OnPropertyChanged(nameof(HasChanges));
            SaveChangesCommand.NotifyCanExecuteChanged();
            CancelChangesCommand.NotifyCanExecuteChanged();
        }

        private void BuildLyrics(IReadOnlyList<lyricsModel> reference, IReadOnlyList<(int TrackId, List<lyricsModel> Lyrics)> perTrack)
        {
            CurrentLyrics.Clear();
            for (int i = 0; i < reference.Count; i++)
            {
                var sources = perTrack
                    .Where(t => i < t.Lyrics.Count)
                    .Select(t => new LyricsRef(t.TrackId, t.Lyrics[i].Id))
                    .ToList();

                CurrentLyrics.Add(LyricsEntryViewModel.FromModel(reference[i], sources));
            }
        }

        #region Relay Commands
        [RelayCommand]
        private void AddTranslation() =>
            CurrentLyrics.Add(LyricsEntryViewModel.New());

        [RelayCommand]
        private void DeleteEntry(LyricsEntryViewModel entry)
        {
            if (entry.ExistsInDatabase)
                entry.Delete = true;
            else
                CurrentLyrics.Remove(entry);
        }

        [RelayCommand(CanExecute = nameof(HasChanges))]
        private async Task SaveChanges()
        {
            if (_workspace.TrackIds.Count == 0) return;

            var edits = CurrentLyrics
                .Where(v => v.HasChanged)
                .Select(v => new LyricsEdit(
                    v.Sources, v.Tag, v.Origin, v.Provider, v.RawLyrics, v.Delete))
                .ToList();

            if (edits.Count == 0) return;

            if (await _lyricsService.SaveLyricsAsync(_workspace.TrackIds, edits))
                Load();
        }

        [RelayCommand(CanExecute = nameof(HasChanges))]
        private void CancelChanges()
        {
            Load();
        }

        [RelayCommand]
        private void SelectExternalFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select Lyrics File",
                Filter = "Lyrics Files|*.lrc;*.txt;*.srt|All Files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                var newEntry = LyricsEntryViewModel.New();
                newEntry.Origin = LyricsOrigin.File;
                newEntry.Provider = dialog.FileName;
                CurrentLyrics.Add(newEntry);
            }
        }
        [RelayCommand]
        private async Task SearchOnWeb()
        {
            loadingCTS?.Cancel();
            loadingCTS?.Dispose();
            loadingCTS = new CancellationTokenSource();

            IsLoading = true;
            try
            {
                var query = _lyricsService.BuildWebSearchForTrackIds(_workspace.TrackIds);
                if (query is null) return;
                var result = await _lyricsWebSearchService.SearchBestMatchAsync(query, cancellationToken: loadingCTS!.Token);
                if (result is null) return;

                var newentry = new LyricsEntryViewModel
                {
                    Tag = "Web Search",
                    Origin = LyricsOrigin.Manual,
                    RawLyrics = result.SyncType switch
                    {
                        LyricsType.enhanced => result.SyncedLyrics,
                        LyricsType.synced => result.SyncedLyrics,
                        LyricsType.plain => result.PlainLyrics,
                        _ => null
                    },
                };

                CurrentLyrics.Add(newentry);
            }
            finally
            {
                loadingCTS?.Dispose();
                loadingCTS = null;
                IsLoading = false;
            }

        }
        #endregion

        private static (bool HasMultipleValues, IReadOnlyList<lyricsModel> Lyrics) ValidateAndFlatten(Dictionary<int, List<lyricsModel>> lyricsByTrackId)
        {
            if (lyricsByTrackId == null || lyricsByTrackId.Count == 0)
                return (false, []);

            var referenceLyrics = lyricsByTrackId.First().Value;

            bool hasMultipleValues = lyricsByTrackId.Values
                .Skip(1)
                .Any(lyrics => !AreLyricsEqual(referenceLyrics, lyrics));

            if (hasMultipleValues)
                return (true, []);
            else
                return (false, referenceLyrics);

        }

        private static bool AreLyricsEqual(List<lyricsModel> referenceLyrics, List<lyricsModel> lyrics)
        {
            if (referenceLyrics.Count != lyrics.Count)
                return false;

            for (int i = 0; i < referenceLyrics.Count; i++)
            {
                var refLyric = referenceLyrics[i];
                var lyric = lyrics[i];
                if (refLyric.Tag != lyric.Tag ||
                    refLyric.Origin != lyric.Origin ||
                    refLyric.Provider != lyric.Provider ||
                    refLyric.LyricsText != lyric.LyricsText)
                {
                    return false;
                }
            }
            return true;
        }
    }

    public partial class LyricsEntryViewModel : ObservableObject
    {
        // Indexed data
        private int? InternalLyricsIds { get; set; }
        public IReadOnlyList<LyricsRef> Sources { get; init; } = [];
        private string? InternalLyricsTag { get; set; }
        private LyricsOrigin? InternalLyricsOrigin { get; set; }
        private string? InternalLyricsProvider { get; set; }
        private string? InternalLyricsRawLyrics { get; set; }

        public int? SourceId => InternalLyricsIds;

        // Editable data
        [ObservableProperty][NotifyPropertyChangedFor(nameof(HasChanged))] public partial string Tag { get; set; } = string.Empty;
        [ObservableProperty][NotifyPropertyChangedFor(nameof(HasChanged))] public partial LyricsOrigin Origin { get; set; } = LyricsOrigin.Manual;
        [ObservableProperty][NotifyPropertyChangedFor(nameof(HasChanged))] public partial string? Provider { get; set; }
        [ObservableProperty][NotifyPropertyChangedFor(nameof(HasChanged))] public partial string? RawLyrics { get; set; }

        // flags
        [ObservableProperty][NotifyPropertyChangedFor(nameof(HasChanged))] public partial bool Delete { get; set; } = false;

        public bool HasChanged =>
            InternalLyricsIds is null || // is new entry
            (InternalLyricsTag is not null && InternalLyricsTag != Tag) ||
            (InternalLyricsOrigin is not null && InternalLyricsOrigin != Origin) ||
            (InternalLyricsProvider is not null && InternalLyricsProvider != Provider) ||
            (InternalLyricsRawLyrics is not null && InternalLyricsRawLyrics != RawLyrics) ||
            Delete;

        public bool ExistsInDatabase => Sources.Count > 0;

        [RelayCommand]
        private void SelectExternalFile()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Select Lyrics File",
                Filter = "Lyrics Files|*.lrc;*.txt;*.srt|All Files|*.*"
            };
            if (dialog.ShowDialog() == true)
            {
                Origin = LyricsOrigin.File;
                Provider = dialog.FileName;
            }
        }

        // Partial methods

        partial void OnOriginChanged(LyricsOrigin value)
        {
            Provider = string.Empty;
        }

        // Factory
        public static LyricsEntryViewModel FromModel(lyricsModel model, IReadOnlyList<LyricsRef> sources) => new()
        {
            InternalLyricsIds = model.Id,
            InternalLyricsTag = model.Tag,
            InternalLyricsOrigin = model.Origin,
            InternalLyricsProvider = model.Provider,
            InternalLyricsRawLyrics = model.LyricsText,
            Tag = model.Tag,
            Origin = model.Origin,
            Provider = model.Provider,
            RawLyrics = model.LyricsText,
            Sources = sources
        };
        public static LyricsEntryViewModel New() => new()
        {
            InternalLyricsIds = null,
            InternalLyricsTag = null,
            InternalLyricsOrigin = null,
            InternalLyricsProvider = null,
            InternalLyricsRawLyrics = null,

            Tag = string.Empty,
            Origin = LyricsOrigin.Manual,
            Provider = string.Empty,
            RawLyrics = string.Empty
        };
    }
}
