using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MusicWrap.Core.Messages;
using MusicWrap.Core.Services.Lyrics;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Core.Threading;
using MusicWrap.UI.Services;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Threading;

using LyricsModel = MusicWrap.Data.Library.Models.Lyrics;

namespace MusicWrap.UI.Features.Lyrics.Viewmodel
{
    public partial class LyricsViewModel : ObservableObject, IRecipient<TrackLyricsChangedMessage>, IDisposable
    {
        private int _activeConsumers;
        private bool _subscribed;
        private bool _disposed;

        private readonly LyricsProviderService _provider;
        private readonly MusicPlayerService _player;
        private readonly IUIDispatcher _dispatcher;
        private readonly TrackActionService _trackActionService;
        private readonly IMessenger _messenger;

        // lyrics sync state
        private readonly DispatcherTimer _scheduler;
        private double _lastEnginePosition;
        private DateTime _lastEngineAtUtc = DateTime.MinValue;
        private double _duration;
        private bool _isPlaying;

        // Versioning state
        private bool _suppressSelection;
        private int _appliedSelectionId;
        private int _loadVersion;



        [ObservableProperty, NotifyPropertyChangedFor(nameof(Lines))]
        public partial ParsedLyrics? Lyrics { get; set; }

        [ObservableProperty, NotifyPropertyChangedFor(nameof(CanSeek))]
        public partial int ActiveIndex { get; set; } = -1;
        [ObservableProperty]
        public partial int ActiveWordIndex { get; set; } = -1;

        [ObservableProperty]
        public partial bool HasLyrics { get; set; }

        [ObservableProperty, NotifyPropertyChangedFor(nameof(CanSeek))]
        public partial bool HasSyncedLyrics { get; set; }

        [ObservableProperty]
        public partial LyricsModel? SelectedLyrics { get; set; } = null;

        [ObservableProperty]
        public partial IReadOnlyList<LyricsModel> AvailableLyrics { get; set; } = [];

        public bool CanSeek => HasSyncedLyrics && Lyrics != null && Lyrics.Lines.Count > 0;

        public IReadOnlyList<LyricsLine> Lines => Lyrics?.Lines ?? [];

        public LyricsViewModel(LyricsProviderService provider, MusicPlayerService player, TrackActionService trackActionService, IUIDispatcher dispatcher, IMessenger messenger)
        {
            _provider = provider;
            _player = player;
            _dispatcher = dispatcher;
            _trackActionService = trackActionService;
            _messenger = messenger;

            _scheduler = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _scheduler.Tick += OnSchedulerTick;

            _messenger.Register<TrackLyricsChangedMessage>(this);
        }
        public void Receive(TrackLyricsChangedMessage message)
        {
            if (_disposed) return;
            if (message.TrackId != _player.CurrentTrackId) return;

            _dispatcher.Invoke(() =>
            {
                if (_disposed || message.TrackId != _player.CurrentTrackId) return;

                _provider.Invalidate();
                _ = LoadAsync();
            });
        }
        public void Activate()
        {
            if (_disposed) return;
            if (++_activeConsumers > 1) return;

            Subscribe();
            _ = LoadAsync();
        }

        public void Deactivate()
        {
            if (_disposed || _activeConsumers == 0) return;
            if (--_activeConsumers > 0) return;

            Unsubscribe();
            _scheduler.Stop();
            _loadVersion++;
        }

        public double GetActiveWordProgress()
        {
            if (Lyrics == null) return 1;

            var idx = ActiveIndex;
            var wi = ActiveWordIndex;
            if (idx < 0 || idx >= Lyrics.Lines.Count) return 1;

            var line = Lyrics.Lines[idx];
            if (wi < 0 || wi >= line.Words.Count) return 1;

            var start = line.Words[wi].Timestamp;
            var end = wi + 1 < line.Words.Count
                ? line.Words[wi + 1].Timestamp
                : (idx + 1 < Lyrics.Lines.Count ? Lyrics.Lines[idx + 1].Timestamp : start);

            var duration = (end - start).TotalSeconds;
            if (duration <= 0) return 1;

            return Math.Clamp((PredictedPosition() - start.TotalSeconds) / duration, 0, 1);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            _player.PositionChanged += OnPositionChanged;
            _player.TrackChanged += OnTrackChanged;
            _player.PlaybackStateChanged += OnPlaybackStateChanged;
            SyncBaseline();
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            _player.PositionChanged -= OnPositionChanged;
            _player.TrackChanged -= OnTrackChanged;
            _player.PlaybackStateChanged -= OnPlaybackStateChanged;
        }
        public void SeekToIndex(int index)
        {
            if (Lyrics == null || !Lyrics.IsSynced) return;
            if ((uint)index >= (uint)Lyrics.Lines.Count) return;
            var target = Lyrics.Lines[index].Timestamp.TotalSeconds;
            _player.Seek(target);
            ActiveIndex = index;
            UpdateActiveWordIndex(TimeSpan.FromSeconds(target));
        }

        #region Relay Commands
        [RelayCommand]
        private void SeekToLine(int index) => SeekToIndex(index);
        [RelayCommand]
        private async Task Refresh()
        {
            _provider.Invalidate();
            await LoadAsync();
        }
        [RelayCommand]
        private void OpenLyricsEditorForCurrent()
        {
            var currentTrack = _player.CurrentTrackId;
            if (currentTrack > 0)
            {
                _trackActionService.ShowTrackInformationDialog([currentTrack], 3);
            }
        }
        #endregion

        #region Internal

        private async Task LoadAsync()
        {
            if (_disposed || _activeConsumers == 0) return;

            var version = ++_loadVersion;
            var result = await _provider.GetCurrentAsync();

            _dispatcher.Invoke(() =>
            {
                if (version != _loadVersion || _disposed || _activeConsumers == 0) return;

                Apply(result);
            });
        }

        private void OnTrackChanged(object? s, string e) => _dispatcher.Invoke(async () =>
        {
            _dispatcher.Invoke(() =>
            {
                _duration = _player.Duration;
                SyncBaseline();
                ScheduleNext();
            });
            _ = LoadAsync();
        });
        private void OnPositionChanged(object? s, double pos) => _dispatcher.Invoke(() =>
        {
            _lastEnginePosition = pos;
            _lastEngineAtUtc = DateTime.UtcNow;
            UpdateActiveState();
            ScheduleNext();
        });
        private void OnPlaybackStateChanged(object? s, ManagedBass.PlaybackState st)
        {
            _dispatcher.Invoke(() =>
            {
                _isPlaying = st == ManagedBass.PlaybackState.Playing;
                if (_isPlaying) SyncBaseline();
                ScheduleNext();
            });
        }
        private void SyncBaseline()
        {
            _lastEnginePosition = _player.CurrentPosition;
            _lastEngineAtUtc = DateTime.UtcNow;
            _duration = _player.Duration;
            _isPlaying = _player.IsPlaying;
        }
        private double PredictedPosition()
        {
            if (!_isPlaying || _lastEngineAtUtc == DateTime.MinValue) return _lastEnginePosition;
            var elapsed = (DateTime.UtcNow - _lastEngineAtUtc).TotalSeconds;
            return Math.Clamp(_lastEnginePosition + elapsed, 0, _duration > 0 ? _duration : double.MaxValue);
        }
        private void Apply(TrackLyricsResult result)
        {
            _suppressSelection = true;
            try
            {
                // Update the available lyrics list, only if it has changed
                if (!AvailableLyrics.SequenceEqual(result.AvailableLyrics))
                {
                    Debug.WriteLine($"AvailableLyrics changed. Count: {result.AvailableLyrics.Count}");
                    AvailableLyrics = [.. result.AvailableLyrics];
                }

                // Update the selected lyrics
                _appliedSelectionId = result.ActiveLyrics?.Id ?? 0;
                SelectedLyrics = result.ActiveLyrics;

                // update the parsed lyrics
                var p = result.ParsedLyrics;
                Lyrics = p;
                HasLyrics = p.HasContent;
                HasSyncedLyrics = p.IsSynced;
                ActiveIndex = -1;
                ActiveWordIndex = -1;
                SyncBaseline();
                //UpdateActiveIndexImmediate();
                UpdateActiveState();
                ScheduleNext();
            }
            finally
            {
                _suppressSelection = false;
            }

        }
        //private void UpdateActiveIndexImmediate()
        //{
        //    OnPropertyChanged(nameof(CanSeek));
        //    if (Lyrics == null || !Lyrics.IsSynced || Lyrics.Lines.Count == 0) return;
        //    var idx = LyricsParser.FindActiveIndex(Lyrics.Lines, TimeSpan.FromSeconds(PredictedPosition()));
        //    if (idx != ActiveIndex) ActiveIndex = idx;
        //}
        private void UpdateActiveState()
        {
            OnPropertyChanged(nameof(CanSeek));

            if (Lyrics == null || !Lyrics.IsSynced || Lyrics.Lines.Count == 0)
            {
                ActiveIndex = -1;
                ActiveWordIndex = -1;
                return;
            }

            var position = TimeSpan.FromSeconds(PredictedPosition());
            var idx = LyricsParser.FindActiveIndex(Lyrics.Lines, position);
            if (idx != ActiveIndex) ActiveIndex = idx;

            UpdateActiveWordIndex(position);
        }
        private void UpdateActiveWordIndex(TimeSpan position)
        {
            var idx = ActiveIndex;
            var wordIdx = -1;

            if (Lyrics != null && idx >= 0 && idx<Lyrics.Lines.Count)
                wordIdx = LyricsParser.FindActiveWordIndex(Lyrics.Lines[idx], position);

            if (wordIdx != ActiveWordIndex) ActiveWordIndex = wordIdx;
        }
        private void ScheduleNext()
        {
            _scheduler.Stop();
            if (!HasSyncedLyrics || !_isPlaying || Lyrics == null || Lyrics.Lines.Count == 0) return;
            var now = PredictedPosition();
            //int nextIdx = ActiveIndex + 1;
            //if (nextIdx < Lyrics.Lines.Count && Lyrics.Lines[nextIdx].Timestamp.TotalSeconds <= now)
            UpdateActiveState();

            double? nextAt = null;

            // next Line
            if (ActiveIndex + 1 < Lyrics.Lines.Count)
                nextAt = Lyrics.Lines[ActiveIndex + 1].Timestamp.TotalSeconds;

            // next word
            if (ActiveIndex >= 0)
            {
                var words = Lyrics.Lines[ActiveIndex].Words;
                for (int i = 0; i < words.Count; i++)
                {
                    var t = words[i].Timestamp.TotalSeconds;
                    if (t > now)
                    {
                        nextAt = nextAt.HasValue ? Math.Min(nextAt.Value, t) : t;
                        break;
                    }
                }
            }

            if (nextAt is not { } target) return;

            var interval = TimeSpan.FromSeconds(Math.Clamp(target - now, 0.01, 5.0));
            _scheduler.Interval = interval;
            _scheduler.Start();
        }
        private void OnSchedulerTick(object? s, EventArgs e)
        {
            _scheduler.Stop();
            UpdateActiveState();
            ScheduleNext();
        }

        #endregion
        #region Partials
        partial void OnSelectedLyricsChanged(LyricsModel? value)
        {
            if (_suppressSelection) return;
            if (value is null || value.Id == _appliedSelectionId) return;

            _provider.SelectLyrics(_player.CurrentTrackId, value.Id);
            _ = LoadAsync();
        }
        #endregion  
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            
            _messenger.UnregisterAll(this);
            Unsubscribe();
            _scheduler.Stop();
            _scheduler.Tick -= OnSchedulerTick;
        }
    }
}
