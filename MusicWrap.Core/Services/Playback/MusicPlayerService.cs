using ManagedBass;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MusicWrap.Core.Queue;
using MusicWrap.Core.Saving;
using MusicWrap.Core.Services.Stats;
using MusicWrap.Core.Sources.Contracts;
using MusicWrap.Core.Sources.Providers.Queue;
using MusicWrap.Core.Threading;
using MusicWrap.Data.Infrastructure.Saving;
using MusicWrap.Data.Library.Models;
using MusicWrap.Data.Player;
using MusicWrap.Data.Player.Models;
using MusicWrap.Data.User.Models;
using System.Diagnostics;

namespace MusicWrap.Core.Services.Playback
{
    public class MusicPlayerService : IBackgroundStartupInitializer, IDisposable
    {
        // Providers
        private readonly IQueueManager _queue;
        private readonly IQueueItemPlaybackResolver _queueItemResolver;
        private readonly MusicLibrary _library;
        private readonly AudioEngine _audioEngine;
        private readonly ILogger<MusicPlayerService> _logger;
        private readonly PlaybackRepository _playbackRepository;
        private readonly IServiceProvider _serviceProvider;
        private readonly IUIDispatcher _dispatcher;
        private readonly MusicWrapSettings _userSettings;
        private ISaveCoordinator? _saveCoordinator;


        private readonly PlaybackHistoryService _playbackHistoryService;
        private readonly Stopwatch _listenTimer = new();
        private readonly Lock _listenLock = new();
        private PlaybackQueueItem? _listenQueueItem;
        private int _listenTrackId;
        private int _listenThresholdSeconds;
        private bool _listenActive;
        private int PlayedThresholdSeconds => Math.Max(1, _userSettings.Playback.PlayedThresholdSeconds);


        private const int MaxErrorCount = 5;
        private int _errorCount;
        private bool _audioEngineInitialized = false;

        public int CurrentIndex => _queue.CurrentIndex;

        private int _currentStream;
        private double _selectedTrackDuration;
        private int _preloadedStream = 0;
        private PlaybackQueueItem? _preloadedQueueItem;
        private readonly SyncProcedure _preloadSync;

        private PlaybackState _playbackState = PlaybackState.Stopped;
        private readonly SyncProcedure _endCallback;

        private int _currentDeviceIndex = -1;
        public int CurrentDeviceIndex
        {
            get => _currentDeviceIndex;
            private set
            {
                _currentDeviceIndex = value;
            }
        }
        private SampleRatePreference _currentSampleRate = SampleRatePreference.Auto; // Auto
        public SampleRatePreference CurrentSampleRate
        {
            get => _currentSampleRate;
            private set
            {
                _currentSampleRate = value;
            }
        }
        private OutputMode _currentOutputMode = OutputMode.WasapiShared;
        public OutputMode CurrentOutputMode
        {
            get => _currentOutputMode;
            private set => _currentOutputMode = value;
        }

        // States

        public bool IsPlaying => _playbackState == PlaybackState.Playing;
        public bool IsPaused => _playbackState == PlaybackState.Paused;
        public double CurrentPosition => _currentStream != 0 ? GetEffectivePosition() : 0.0;
        public double Duration => _currentStream != 0 ? _currentTrackDuration : _selectedTrackDuration;

        private double _currentTrackDuration;

        private bool _isTransitioningTrack = false;
        private bool _disposed;
        private readonly Lock _audioStateLock = new();


        // Waveform
        private const int MaxWaveformCacheEntries = 64;
        private const int MaxWaveformDataPoints = 8000;

        private readonly record struct WaveformCacheKey(int TrackId, int DataPoints);

        private readonly Dictionary<WaveformCacheKey, float[]> _waveformCache = [];
        private readonly Dictionary<WaveformCacheKey, LinkedListNode<WaveformCacheKey>> _waveformCacheNodes = [];
        private readonly LinkedList<WaveformCacheKey> _waveformCacheLru = [];
        private readonly Dictionary<WaveformCacheKey, Lazy<Task<float[]>>> _waveformTasks = [];
        private readonly object _waveformCacheLock = new();
        private readonly CancellationTokenSource _waveformLifetime = new();

        private sealed record WaveformRequest(
           Track Track,
           int DataPoints,
           int RequestVersion,
           CancellationToken CancellationToken
       );


        private double _trackedPositon = 0.0;
        private DateTime _trackedPositionUtc = DateTime.MinValue;


        public float Volume
        {
            get => _userSettings.Playback.PreferredVolume;
            set
            {
                var v = Math.Clamp(value, 0f, 1f);
                if (Math.Abs(_userSettings.Playback.PreferredVolume - v) < 0.0001f) return;
                _userSettings.Playback.PreferredVolume = v;
                if (_currentStream != 0) _audioEngine.SetVolume(_currentStream, _userSettings.Playback.PreferredVolume);
                _dispatcher.Invoke(() => VolumeChanged?.Invoke(this, _userSettings.Playback.PreferredVolume));
                EnqueueSave(SaveKind.Settings);
            }
        }

        public int CurrentTrackId => _queue.CurrentItem?.LibraryId ?? 0;

        public string CurrentTrackPath => _queue.CurrentItem?.Source ?? string.Empty;

        public int QueueCount => _queue.Items.Count;
        public RepeatMode RepeatMode
        {
            get => _userSettings.Playback.RepeatMode;
            set
            {
                if (_userSettings.Playback.RepeatMode == value)
                {
                    return;
                }

                _userSettings.Playback.RepeatMode = value;
                EnqueueSave(SaveKind.Settings);
            }
        }

        public bool IsShuffleEnabled => _userSettings.Playback.IsShuffleEnabled;

        public ContinueMode ContinueMode
        {
            get => _userSettings.Playback.ContinueMode;
            set
            {
                if (_userSettings.Playback.ContinueMode == value)
                {
                    return;
                }

                _userSettings.Playback.ContinueMode = value;
                EnqueueSave(SaveKind.Settings);
            }
        }

        public int CurrentplaybackIndex
        {
            get
            {
                var order = GetPlaybackOrder();
                if (order.Length == 0)
                    return 0;

                int idx = Array.IndexOf(order, _queue.CurrentIndex);
                return idx >= 0 ? idx : 0;
            }
        }

        public int GetCurrentOutputSampleRate() => _audioEngine.CurrentOutputSampleRate;

        public MusicPlayerService(
            MusicLibrary library,
            IQueueManager queueManager,
            IQueueItemPlaybackResolver queueItemPlaybackResolver,
            PlaybackRepository playbackRepository,
            IServiceProvider serviceProvider,
            ILogger<MusicPlayerService> logger,
            IUIDispatcher dispatcher,
            MusicWrapSettings userSettings,
            PlaybackHistoryService playbackEventsService
            )
        {
            _library = library;
            _queue = queueManager;
            _queueItemResolver = queueItemPlaybackResolver;
            _playbackRepository = playbackRepository;
            _serviceProvider = serviceProvider;
            _logger = logger;
            _dispatcher = dispatcher;
            _userSettings = userSettings;
            _playbackHistoryService = playbackEventsService;

            _audioEngine = new AudioEngine();

            _endCallback = OnTrackEndedInternal;
            _preloadSync = OnPreloadSync;

            _queue.QueueChanged += QueueOnQueueChanged;
            _queue.CurrentChanged += QueueOnCurrentChanged;
        }

        public void InitializeAudioEngine()
        {
            if (_audioEngineInitialized) return;

            var result = _audioEngine.Initialize(CurrentDeviceIndex, 44100, CurrentOutputMode);
            if (!result)
            {
                var err = _audioEngine.GetLastError();
                _logger.LogCritical("Failed to initialize audio engine with device index {DeviceIndex}, error code: {ErrorCode}", CurrentDeviceIndex, err);
            }
            _audioEngineInitialized = true;
        }

        public void LoadInitialState()
        {
            if (_userSettings == null)
            {
                return;
            }

            try
            {
                ApplyPreferredAudioSettings(_userSettings);
                Volume = Math.Clamp(_userSettings.Playback.PreferredVolume, 0f, 1f);

                var startupBehavior = _userSettings.StartupBehavior;
                if (startupBehavior == StartupBehavior.StartClean)
                {
                    _playbackRepository.Clear();
                    ClearQueue();
                    return;
                }

                var snapshot = _playbackRepository.Load();
                if (snapshot.TrackIds == null || snapshot.TrackIds.Length == 0)
                {
                    ClearQueue();
                    return;
                }

                var validIds = new HashSet<int>(_library.Tracks.Select(t => t.Id));
                var queue = snapshot.TrackIds.Where(validIds.Contains).ToArray();
                if (queue.Length == 0)
                {
                    _playbackRepository.Clear();
                    ClearQueue();
                    return;
                }

                SetQueue(queue, false);
                _queue.SetShuffle(_userSettings.Playback.IsShuffleEnabled);
                if (_userSettings.Playback.IsShuffleEnabled && snapshot.PlaybackOrderIndices is { Length: > 0 })
                {
                    SetPlaybackOrder(snapshot.PlaybackOrderIndices);
                }

                int index = snapshot.CurrentIndex;
                if (index < 0 || index >= queue.Length)
                    index = 0;

                if (queue.Length > 0)
                {
                    LoadIndex(index, false);
                    _audioEngine.EnsureMixerStarted();
                }


                switch (startupBehavior)
                {
                    case StartupBehavior.StartClean:

                        break;
                    case StartupBehavior.RestoreQueueOnly:
                        break;
                    case StartupBehavior.RestoreQueueAndIndexOnly:
                        break;

                    case StartupBehavior.RestorePosition:
                        _audioEngine.EnsureMixerStarted();
                        Seek(snapshot.PositionInSeconds);
                        break;
                    case StartupBehavior.RestorePlayback:
                        _audioEngine.EnsureMixerStarted();
                        Seek(snapshot.PositionInSeconds);
                        if ((ManagedBass.PlaybackState)snapshot.PlaybackStateValue == ManagedBass.PlaybackState.Playing)
                        {
                            Play();
                        }
                        break;
                    default:
                        Stop();
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to restore initial player state, starting clean");
                ClearQueue();
            }

            EnqueueSave(SaveKind.Playback);
        }

        void IStartupInitializer.Initialize() => LoadInitialState();

        public event EventHandler<string>? TrackChanged;
        public event EventHandler? TrackEnded;
        public event EventHandler<PlaybackState>? PlaybackStateChanged;
        public event EventHandler<double>? PositionChanged;
        public event EventHandler<int[]>? QueueChanged;
        public event EventHandler<int>? DeviceIndexChanged;
        public event EventHandler<SampleRateChangedEventArgs>? SampleRateChanged;
        public event EventHandler<OutputMode>? OutputModeChanged;
        public event EventHandler<float>? VolumeChanged;
        public event EventHandler<bool>? ShuffleStateChanged;

        public void LoadIndex(int index, bool autoplay)
        {
            if (index < 0 || index >= _queue.Items.Count)
                return;
            _isTransitioningTrack = true;
            try
            {
                _queue.Jump(index);
                StartPlaybackOfCurrent(autoplay);
            }
            finally
            {
                _isTransitioningTrack = false;
            }
        }

        public void Play()
        {
            if (_currentStream == 0)
            {
                if (_queue.Items.Count == 0) return;

                _isTransitioningTrack = true;
                try
                {
                    if (_queue.CurrentIndex < 0 || _queue.CurrentIndex >= _queue.Items.Count)
                        _queue.Jump(0);

                    StartPlaybackOfCurrent();
                }
                finally
                {
                    _isTransitioningTrack = false;
                }

                return;
            }

            _audioEngine.StartMixer();
            _trackedPositionUtc = DateTime.UtcNow;
            bool wasPaused = _playbackState == PlaybackState.Paused;
            SetPlaybackState(PlaybackState.Playing);
            EnsureListenBegun();
            //if (CurrentPosition >= PlayedThresholdSeconds)
            //    MarkPlayed();

            EnqueueSave(SaveKind.Playback);
        }

        public void Pause()
        {
            if (_currentStream == 0)
                return;

            _audioEngine.PauseMixer();
            lock (_listenLock)
                _listenTimer.Stop();
            _trackedPositon = GetEffectivePosition();
            _dispatcher.Invoke(() => PositionChanged?.Invoke(this, _trackedPositon));
            SetPlaybackState(PlaybackState.Paused);
            EnqueueSave(SaveKind.Playback);
        }

        public void TogglePlayPause()
        {
            if (IsPlaying)
            {
                Pause();
            }
            else
            {
                Play();
            }
        }

        public void Stop(bool hardStop = false)
        {
            Pause();
            Seek(0.0);
            SetPlaybackState(PlaybackState.Stopped);

            if (hardStop)
            {
                _trackedPositon = 0.0;
                _trackedPositionUtc = DateTime.MinValue;

                int currentStream;
                int preloadedStream;
                lock (_audioStateLock)
                {
                    currentStream = _currentStream;
                    _currentStream = 0;
                    preloadedStream = _preloadedStream;
                    _preloadedStream = 0;
                    _preloadedQueueItem = null;
                }
                if (currentStream != 0) _audioEngine.DetachTrack(currentStream);
                FreeStream(currentStream);
                _currentTrackDuration = 0.0;
                FreeStream(preloadedStream);

                _audioEngine.StopMixer();
            }

            EnqueueSave(SaveKind.Playback);
        }

        public void Next()
        {
            _isTransitioningTrack = true;
            try
            {
                var next = _queue.Next();
                if (next == null)
                {
                    FinishCurrentListen();
                    Stop();
                    return;
                }
                StartPlaybackOfCurrent();
                _audioEngine.FlushOutputBuffer();
            }
            finally
            {
                _isTransitioningTrack = false;
            }
        }

        public void Previous()
        {
            _isTransitioningTrack = true;
            try
            {
                var prev = _queue.Previous();
                if (prev == null) return;
                StartPlaybackOfCurrent();
                _audioEngine.FlushOutputBuffer();
            }
            finally
            {
                _isTransitioningTrack = false;
            }
        }

        public void Seek(double seconds)
        {
            if (_currentStream == 0) return;

            var target = Math.Clamp(seconds, 0.0, Duration);
            //var seekOk = _audioEngine.SetPosition(_currentStream, seconds);
            var seekOk = _audioEngine.SetPosition(_currentStream, target);

            if (!seekOk && _audioEngine.GetLastError() == ManagedBass.Errors.Position)
            {
                if (RebuildCurrentStreamAt(target))
                {
                    EnqueueSave(SaveKind.Playback);
                    return;
                }
            }

            if (seekOk)
            {
                _trackedPositon = target;
                _trackedPositionUtc = DateTime.UtcNow;

                _dispatcher.Invoke(() => PositionChanged?.Invoke(this, target)); // update position immediately after seek

                //if (IsPlaying && target >= PlayedThresholdSeconds)
                //    MarkPlayed();

                EnqueueSave(SaveKind.Playback);
            }
            else
            {
                _logger.LogWarning("Failed to seek to {Seconds:0.00}s, error code: {ErrorCode}", seconds, _audioEngine.GetLastError());
            }
        }

        public void FlushPlaybackState()
        {
            EnqueueSave(SaveKind.Playback);
        }

        public void SetVolume(float volume) => Volume = volume;

        public void PlayIndex(int index)
        {
            if (index < 0 || index >= _queue.Items.Count)
                return;

            _isTransitioningTrack = true;
            try
            {
                _queue.Jump(index);
                StartPlaybackOfCurrent();
            }
            finally
            {
                _isTransitioningTrack = false;
            }
        }

        public void PlayIndex(IEnumerable<int> indices)
        {
            if (indices is null || indices.Count() == 0) return;

            int queueLength = GetPlaybackOrder().Length;
            if (queueLength == 0) return;

            var sortedIndices = indices
                .Where(i => i >= 0 && i < queueLength)
                .Distinct()
                .OrderBy(i => i)
                .ToList();

            if (sortedIndices.Count == 0) return;
            int playIndex = sortedIndices[0];
            var nextIndices = sortedIndices.Skip(1).ToList();
            // move next indices to be right after the playIndex
            if (nextIndices.Count > 0)
            {
                ReorderQueue(nextIndices, playIndex + 1);
            }
            // play the first index
            PlayIndex(playIndex);
        }

        public void AddIndicesToNext(IEnumerable<int> indices)
        {
            if (indices is null || indices.Count() == 0) return;

            int queueLength = GetPlaybackOrder().Length;
            if (queueLength == 0) return;
            int currentIndex = CurrentIndex;
            var toMove = indices
                .Where(i => i >= 0 && i < queueLength)
                .Distinct()
                .OrderBy(i => i)
                .Where(i => i != currentIndex)
                .ToList();
            if (toMove.Count == 0) return;
            int targetIndex = currentIndex >= 0 ? currentIndex + 1 : 0;
            targetIndex = Math.Min(targetIndex, queueLength);
            ReorderQueue(toMove, targetIndex);
        }

        public void ToggleShuffle()
        {
            SetShuffle(!_queue.IsShuffleEnabled);
        }

        public void SetShuffle(bool enabled)
        {
            if (_userSettings.Playback.IsShuffleEnabled == enabled) return;
            _queue.SetShuffle(enabled);
            _dispatcher.Invoke(() => ShuffleStateChanged?.Invoke(this, enabled));
            EnqueueSave(SaveKind.Settings);
        }

        public void SetSilentIndex(int index)
        {
            if (index < 0 || index >= _queue.Items.Count)
                return;
            _queue.Jump(index);
            UpdateSelectedTrackState();
            EnqueueSave(SaveKind.Playback);
        }

        public void AddToQueue(int TrackId)
        {
            var item = CreateQueueItemFromTrackId(TrackId);
            if (item == null) return;
            _queue.AddLast([item]);
            EnqueueSave(SaveKind.Playback);
        }

        public void AddToQueue(IEnumerable<int> TrackIds)
        {
            var items = TrackIds
                .Select(CreateQueueItemFromTrackId)
                .Where(item => item != null)
                .ToList();
            if (items.Count == 0) return;
            _queue.AddLast(items!);
            EnqueueSave(SaveKind.Playback);
        }
        public void AddToNextInQueue(IEnumerable<int> TrackIds)
        {
            var items = TrackIds
                .Select(CreateQueueItemFromTrackId)
                .Where(item => item != null)
                .ToList();
            if (items.Count == 0) return;
            _queue.AddNext(items!);
            EnqueueSave(SaveKind.Playback);
        }
        public void AddToNextAndPlay(IEnumerable<int> TrackIds)
        {
            var items = TrackIds
                .Select(CreateQueueItemFromTrackId)
                .Where(item => item != null)
                .ToList();
            if (items.Count == 0) return;
            _queue.AddNext(items!);
            EnqueueSave(SaveKind.Playback);
            PlayIndex(_queue.CurrentIndex + 1);
        }
        public void SetQueue(IEnumerable<int> TrackIds, bool CalculateNewIndex = false)
        {
            var list = TrackIds as IList<int> ?? TrackIds.ToList();

            int newIndex = list.Count > 0 ? 0 : -1;

            if (CalculateNewIndex && list.Count > 0)
            {
                int currentTrackId = CurrentTrackId;
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == currentTrackId)
                    {
                        newIndex = i;
                        break;
                    }
                }
            }
            var items = list
                .Select(CreateQueueItemFromTrackId)
                .Where(item => item != null)
                .ToList();
            _queue.Set(items!, newIndex);
            EnqueueSave(SaveKind.Playback);
        }
        public void ClearQueue()
        {
            FinishCurrentListen();
            Stop(true);
            _queue.Clear();
            EnqueueSave(SaveKind.Playback);
        }

        public void RemoveFromQueue(int index)
        {
            if (index < 0 || index >= _queue.Items.Count)
                return;

            bool wasPlaying = IsPlaying;
            bool wasPaused = IsPaused;
            bool removingCurrent = index == _queue.CurrentIndex;

            FinishCurrentListen();
            _queue.RemoveAt(index);
            HandleCurrentAfterRemoval(removingCurrent, wasPlaying, wasPaused);
            EnqueueSave(SaveKind.Playback);
        }

        public void RemoveFromQueue(IEnumerable<int> indices)
        {
            if (indices == null) return;
            var validIndices = indices
                .Where(i => i >= 0 && i < _queue.Items.Count)
                .Distinct()
                .ToList();
            if (validIndices.Count == 0) return;
            int currentIndex = _queue.CurrentIndex;
            bool removingCurrent = currentIndex >= 0 && validIndices.Contains(currentIndex);
            bool wasPlaying = IsPlaying;
            bool wasPaused = IsPaused;

            FinishCurrentListen();
            _queue.Remove(validIndices);
            HandleCurrentAfterRemoval(removingCurrent, wasPlaying, wasPaused);
            EnqueueSave(SaveKind.Playback);
        }

        private void HandleCurrentAfterRemoval(bool removingCurrent, bool wasPlaying, bool wasPaused)
        {
            if (!removingCurrent) return;
            if (_queue.Items.Count == 0)
            {
                Stop(true);
                return;
            }
            if (wasPlaying || wasPaused)
            {
                _isTransitioningTrack = true;
                try
                {
                    StartPlaybackOfCurrent(autoplay: wasPlaying);
                }
                finally
                {
                    _isTransitioningTrack = false;
                }
            }
            else
            {
                UpdateSelectedTrackState();
            }
        }

        public void ReorderQueue(IEnumerable<int> fromIndices, int toIndex)
        {
            _queue.Move(fromIndices, toIndex);
            EnqueueSave(SaveKind.Playback);
        }
        public void ReorderTrackById(int sourceTrackId, int targetTrackId, bool placeAfterTarget)
        {
            int sourcePlaybackIndex = _queue.GetIndexForTrackId(sourceTrackId);
            int targetPlaybackIndex = _queue.GetIndexForTrackId(targetTrackId);
            if (sourcePlaybackIndex < 0 || targetPlaybackIndex < 0 || sourcePlaybackIndex == targetPlaybackIndex)
                return;
            int toIndex = placeAfterTarget ? targetPlaybackIndex + 1 : targetPlaybackIndex;
            toIndex = Math.Clamp(toIndex, 0, _queue.Items.Count);
            _queue.Move([sourcePlaybackIndex], toIndex);
            EnqueueSave(SaveKind.Playback);
        }

        public int[] GetQueue()
        {
            return _queue.Items.Count == 0
                ? Array.Empty<int>()
                : _queue.Items.Select(item => item.LibraryId ?? 0).ToArray();
        }

        public int[] GetPlaybackOrder()
        {
            return _queue.GetPlaybackOrderIndices();
        }
        public int[] GetPlaybackOrderTracks()
        {
            var baseQueue = GetQueue();
            var order = GetPlaybackOrder();

            if (order.Length == 0)
                return baseQueue;

            return order
                .Where(i => i >= 0 && i < baseQueue.Length)
                .Select(i => baseQueue[i])
                .ToArray();
        }
        public int[] GetPlaybackIndices(IEnumerable<int> trackIds)
        {
            return _queue.GetIndicesForTrackIds(trackIds);
        }

        public void SetPlaybackOrder(int[] playbackOrderIndices)
        {
            _queue.SetPlaybackOrder(playbackOrderIndices);
        }

        public void PlayTrack(int TrackId)
        {
            int index = _queue.GetIndexForTrackId(TrackId);
            if (index < 0)
            {
                var item = CreateQueueItemFromTrackId(TrackId);
                if (item == null) return;
                _queue.AddLast([item]);
                index = _queue.Items.Count - 1;
            }

            _isTransitioningTrack = true;
            try
            {
                _queue.Jump(index);
                StartPlaybackOfCurrent();
            }
            finally
            {
                _isTransitioningTrack = false;
            }
            EnqueueSave(SaveKind.Playback);
        }

        private void UpdateSelectedTrackState()
        {
            var item = _queue.CurrentItem;
            if (item == null)
            {
                _selectedTrackDuration = 0;

                if (!_isTransitioningTrack)
                {
                    _dispatcher.Invoke(() =>
                    {
                        TrackChanged?.Invoke(this, string.Empty);
                    });
                }
                return;
            }

            Track? track = null;
            if (item.LibraryId.HasValue)
            {
                track = _library.Tracks.FirstOrDefault(t => t.Id == item.LibraryId.Value);
            }

            if (track == null)
            {
                _selectedTrackDuration = 0;

                if (!_isTransitioningTrack)
                {
                    _dispatcher.Invoke(() =>
                    {
                        TrackChanged?.Invoke(this, item.DisplayTitle ?? item.Source);
                    });
                }
                return;
            }

            _selectedTrackDuration = track.Duration > 0 ? track.Duration : 0;
            var trackRef = string.IsNullOrWhiteSpace(track.Path) ? (track.SourceUri ?? string.Empty) : track.Path;
            if (!_isTransitioningTrack)
            {
                _dispatcher.Invoke(() => TrackChanged?.Invoke(this, trackRef));
            }

        }

        public void ChangeOutputDevice(int deviceIndex)
        {
            if (deviceIndex == _currentDeviceIndex) return;

            bool shouldResume = IsPlaying;

            double position = CurrentPosition;

            Stop(true);

            int sr = CurrentSampleRate > 0 ? (int)CurrentSampleRate : _audioEngine.CurrentOutputSampleRate;
            bool appliedPreferred = TryReinitializeOutput(deviceIndex, sr, CurrentOutputMode);
            if (!appliedPreferred && !TryReinitializeOutput(-1, 44100, OutputMode.WasapiShared))
            {
                return;
            }

            CurrentDeviceIndex = appliedPreferred ? deviceIndex : -1;
            CurrentOutputMode = _audioEngine.GetCurrentOutputMode();
            if (!appliedPreferred)
            {
                CurrentSampleRate = SampleRatePreference.Auto;
            }

            FlushPlaybackSettings();

            if (_queue.Items.Count > 0 && _queue.CurrentIndex >= 0 && _queue.CurrentIndex < _queue.Items.Count)
            {
                StartPlaybackOfCurrent(shouldResume);
                if (position > 0 && !shouldResume)
                {
                    Seek(position);
                }
            }
            _dispatcher.Invoke(() => DeviceIndexChanged?.Invoke(this, CurrentDeviceIndex));
            EnqueueSave(SaveKind.Settings);
            EnqueueSave(SaveKind.Playback);
        }

        public void ChangeSampleRate(SampleRatePreference sampleRate)
        {
            if (sampleRate == _currentSampleRate) return;

            bool shouldResume = IsPlaying;
            var position = CurrentPosition;

            Stop(true);
            int currentSampleRate = CurrentSampleRate > 0 ? (int)CurrentSampleRate : _audioEngine.CurrentOutputSampleRate;
            int targetSampleRate = sampleRate > 0 ? (int)sampleRate : currentSampleRate;
            bool appliedPreferred = TryReinitializeOutput(CurrentDeviceIndex, targetSampleRate, CurrentOutputMode);
            if (!appliedPreferred && !TryReinitializeOutput(-1, 44100, OutputMode.WasapiShared))
            {
                return;
            }

            CurrentSampleRate = appliedPreferred ? sampleRate : SampleRatePreference.Auto;
            CurrentOutputMode = _audioEngine.GetCurrentOutputMode();
            if (!appliedPreferred)
            {
                CurrentDeviceIndex = -1;
            }

            FlushPlaybackSettings();

            if (_queue.Items.Count > 0 && _queue.CurrentIndex >= 0 && _queue.CurrentIndex < _queue.Items.Count)
            {
                StartPlaybackOfCurrent(shouldResume);
                if (!shouldResume && position > 0) Seek(position);
            }

            _dispatcher.Invoke(() => SampleRateChanged?.Invoke(this, new SampleRateChangedEventArgs
            {
                PreferedSampleRate = CurrentSampleRate,
                EffectiveSampleRate = _audioEngine.CurrentOutputSampleRate
            }));
            EnqueueSave(SaveKind.Settings);
            EnqueueSave(SaveKind.Playback);
        }

        public void ChangeOutputMode(OutputMode outputMode)
        {
            if (outputMode == _currentOutputMode) return;

            bool shouldResume = IsPlaying;
            double position = CurrentPosition;
            Stop(true);
            int sr = CurrentSampleRate > 0 ? (int)CurrentSampleRate : _audioEngine.CurrentOutputSampleRate;
            bool appliedPreferred = TryReinitializeOutput(CurrentDeviceIndex, sr, outputMode);
            if (!appliedPreferred && !TryReinitializeOutput(-1, 44100, OutputMode.WasapiShared))
            {
                return;
            }

            CurrentOutputMode = _audioEngine.GetCurrentOutputMode();
            if (!appliedPreferred)
            {
                CurrentDeviceIndex = -1;
                CurrentSampleRate = SampleRatePreference.Auto;
            }

            FlushPlaybackSettings();

            if (_queue.Items.Count > 0 && _queue.CurrentIndex >= 0 && _queue.CurrentIndex < _queue.Items.Count)
            {
                StartPlaybackOfCurrent(shouldResume);
                if (position > 0 && !shouldResume)
                {
                    Seek(position);
                }
            }

            _dispatcher.Invoke(() => OutputModeChanged?.Invoke(this, CurrentOutputMode));
            EnqueueSave(SaveKind.Settings);
            EnqueueSave(SaveKind.Playback);
        }

        private void FlushPlaybackSettings()
        {
            _userSettings.Playback.PreferredDeviceIndex = CurrentDeviceIndex;
            _userSettings.Playback.PreferredSampleRate = CurrentSampleRate;
            _userSettings.Playback.PreferredOutputMode = CurrentOutputMode;
        }

        public (int Index, string Name)[] GetAvailableDevices()
        {
            return _audioEngine.GetOutputDevices();
        }
        public (float[] Magnitudes, int FftSize) GetSpectrumMagnitudes()
            => _audioEngine.GetSpectrumMagnitudes();
        public PlaybackQueueSnapshot BuildPlaybackSnapshot()
        {
            return new PlaybackQueueSnapshot
            {
                TrackIds = GetQueue(),
                CurrentIndex = CurrentIndex,
                PlaybackOrderIndices = GetPlaybackOrder(),
                PositionInSeconds = CurrentPosition,
                PlaybackStateValue = (int)_playbackState
            };
        }

        private void ApplyPreferredAudioSettings(MusicWrapSettings settings)
        {
            int requestedDevice = settings.Playback.PreferredDeviceIndex;
            var availableDevices = GetAvailableDevices();
            bool requestedDeviceExists = requestedDevice < 0 || availableDevices.Any(d => d.Index == requestedDevice);
            int safeDevice = requestedDeviceExists ? requestedDevice : -1;

            var preferredMode = settings.Playback.PreferredOutputMode;
            var preferredSampleRate = settings.Playback.PreferredSampleRate;
            int safeSampleRate = preferredSampleRate > 0 ? (int)preferredSampleRate : 44100;

            bool appliedPreferred = TryReinitializeOutput(safeDevice, safeSampleRate, preferredMode);
            if (!appliedPreferred)
            {
                _logger.LogError("Failed to apply preferred audio settings, falling back to default output");
                if (!TryReinitializeOutput(-1, 44100, OutputMode.WasapiShared))
                {
                    _logger.LogCritical("Failed to initialize fallback audio output");
                }
            }

            CurrentDeviceIndex = appliedPreferred ? safeDevice : -1;
            CurrentOutputMode = _audioEngine.GetCurrentOutputMode();
            CurrentSampleRate = preferredSampleRate;
        }

        private bool TryReinitializeOutput(int deviceIndex, int sampleRate, OutputMode outputMode)
        {
            int initSampleRate = sampleRate > 0 ? sampleRate : 44100;
            var ok = _audioEngine.Reinitialize(deviceIndex, initSampleRate, outputMode);
            if (!ok)
            {
                var err = _audioEngine.GetLastError();
                _logger.LogWarning(
                    "Audio reinitialize failed for device {DeviceIndex}, sample rate {SampleRate}, mode {OutputMode}. Error: {ErrorCode}",
                    deviceIndex,
                    initSampleRate,
                    outputMode,
                    err);
            }

            return ok;
        }

        private void EnqueueSave(SaveKind kind)
        {
            _saveCoordinator ??= _serviceProvider.GetRequiredService<ISaveCoordinator>();
            _saveCoordinator?.Enqueue(kind);
        }

        #region Playback Logs
        private void EnsureListenBegun(bool autoplay = true)
        {
            var item = _queue.CurrentItem;

            lock (_listenLock)
            {
                if (!_listenActive || !ReferenceEquals(_listenQueueItem, item))
                {
                    _listenQueueItem = item;
                    _listenTrackId = item?.LibraryId ?? 0;
                    _listenThresholdSeconds = PlayedThresholdSeconds;
                    _listenTimer.Restart();
                    _listenActive = true;
                }

                if (autoplay)
                    _listenTimer.Start();
                else
                    _listenTimer.Stop();
            }
        }

        private void FinishCurrentListen()
        {
            int trackId;
            int seconds;
            int threshold;
            bool shouldFinish;

            lock (_listenLock)
            {
                shouldFinish = _listenActive;
                trackId = _listenTrackId;
                threshold = _listenThresholdSeconds;
                seconds = (int)_listenTimer.Elapsed.TotalSeconds;

                _listenActive = false;
                _listenQueueItem = null;
                _listenTimer.Reset();
            }

            if (shouldFinish &&
                trackId > 0 &&
                seconds >= threshold)
            {
                _playbackHistoryService.Publish(
                    PlayedTrackEvent.Create(trackId, seconds));
            }
        }
        private void FinishPreviousListenIfNeeded(PlaybackQueueItem? incomingItem)
        {
            bool shouldFinish;

            lock (_listenLock)
            {
                shouldFinish = _listenActive &&
                    (_isTransitioningTrack ||
                     !ReferenceEquals(_listenQueueItem, incomingItem));
            }

            if (shouldFinish)
                FinishCurrentListen();
        }
        #endregion

        private void StartPlaybackOfCurrent(bool autoplay = true)
        {
            var item = _queue.CurrentItem;
            FinishPreviousListenIfNeeded(item);

            if (item == null)
            {
                _errorCount++;
                if (_errorCount >= MaxErrorCount) Stop();
                else Next();
                return;
            }

            var track = item.LibraryId.HasValue
                ? _library.Tracks.FirstOrDefault(t => t.Id == item.LibraryId.Value)
                : null;

            int newStream = AcquireNextStream(item);
            if (newStream == 0)
            {
                var err = _audioEngine.GetLastError();
                _logger.LogWarning("Failed to acquire stream for track {TrackId}, error code: {ErrorCode}", item.LibraryId, err);
                _errorCount++;
                if (_errorCount >= MaxErrorCount)
                {
                    _logger.LogError("Max error count reached, stopping playback");
                    Stop();
                    return;
                }
                Next();
                return;
            }

            int actualStreamRate = _audioEngine.GetStreamFormat(newStream).SampleRate;

            int requestedSampleRate = GetRequiredMixerRate(newStream, item);
            int previousMixerRate = _audioEngine.CurrentMixerSampleRate;
            _audioEngine.PrepareOutputForTrack(requestedSampleRate);

            int previousStream;
            lock (_audioStateLock)
            {
                previousStream = _currentStream;
                _currentStream = newStream;
            }

            if (previousStream != 0)
            {
                _audioEngine.DetachTrack(previousStream);
                FreeStream(previousStream);
            }

            //bool prepareOk = _audioEngine.PrepareTrack(_currentStream, requestedSampleRate);

            if (!TryPrepareStream(_currentStream, requestedSampleRate, previousMixerRate, out bool mixerRecreated))
            {
                _logger.LogError("Failed to prepare track for playback");
                _errorCount++;
                if (_errorCount >= MaxErrorCount) Stop();
                else Next();
                return;
            }

            _errorCount = 0;

            var trackRef = track != null
                    ? (string.IsNullOrWhiteSpace(track.Path) ? (track.SourceUri ?? string.Empty) : track.Path)
                    : (item.DisplayTitle ?? item.Source);

            CompletePreparedStream(
                _currentStream,
                autoplay,
                mixerRecreated,
                raiseTrackChanged: true,
                trackReference: trackRef
                );
        }
        private bool TryPrepareStream(
            int stream,
            int requiredRate,
            int previousMixerRate,
            out bool mixerRecreated
            )
        {
            mixerRecreated = false;

            if (!_audioEngine.PrepareTrack(stream, requiredRate))
                return false;

            mixerRecreated =
                _audioEngine.CurrentMixerSampleRate != previousMixerRate;

            return true;
        }
        private void CompletePreparedStream(
            int stream,
            bool autoplay,
            bool mixerRecreated,
            bool raiseTrackChanged,
            string? trackReference
            )
        {
            _audioEngine.SetVolume(stream, _userSettings.Playback.PreferredVolume);
            _audioEngine.SetEndCallback(stream, _endCallback, false);

            ArmPreloadSync(stream);

            if (autoplay)
            {
                if (!_audioEngine.StartMixer())
                {
                    _logger.LogWarning(
                        "Failed to start mixer after installing stream, error code: {ErrorCode}",
                        _audioEngine.GetLastError());
                }

                SetPlaybackState(PlaybackState.Playing);
            }
            else
            {
                _audioEngine.StartMixer();
                _audioEngine.PauseMixer();
                SetPlaybackState(PlaybackState.Paused);
            }

            if (mixerRecreated)
                _audioEngine.FlushOutputBuffer();

            _trackedPositon = 0.0;
            _trackedPositionUtc = DateTime.UtcNow;

            EnsureListenBegun(autoplay);

            var snapshot = CreateQueueSnapshot();
            var effectiveSampleRate = _audioEngine.CurrentMixerSampleRate;

            _dispatcher.Invoke(() =>
            {
                SampleRateChanged?.Invoke(
                    this,
                    new SampleRateChangedEventArgs
                    {
                        PreferedSampleRate = CurrentSampleRate,
                        EffectiveSampleRate = effectiveSampleRate
                    });

                if (raiseTrackChanged)
                    TrackChanged?.Invoke(this, trackReference ?? string.Empty);

                QueueChanged?.Invoke(this, snapshot);
                PositionChanged?.Invoke(this, 0.0);
            });

            if (!raiseTrackChanged)
                UpdateSelectedTrackState();

            EnqueueSave(SaveKind.Playback);
        }

        private int GetRequiredMixerRate(int stream, PlaybackQueueItem item)
        {
            if (CurrentSampleRate != SampleRatePreference.Auto)
                return (int)CurrentSampleRate;

            var actualRate = _audioEngine.GetStreamFormat(stream).SampleRate;
            if (actualRate > 0)
                return actualRate;

            var track = item.LibraryId.HasValue
                ? _library.Tracks.FirstOrDefault(t => t.Id == item.LibraryId.Value)
                : null;

            return track?.SamplingRate > 0
                ? track.SamplingRate
                : 44100;
        }

        private void SetPlaybackState(PlaybackState state)
        {
            if (_playbackState == state)
                return;

            _playbackState = state;

            _dispatcher.Invoke(() => PlaybackStateChanged?.Invoke(this, _playbackState));
        }

        private void OnTrackEndedInternal(int handle, int channel, int data, IntPtr user)
        {
            if (channel != _currentStream) return;

            FinishCurrentListen();

            _ = _dispatcher.InvokeAsync(() => TrackEnded?.Invoke(this, EventArgs.Empty));

            if (RepeatMode == RepeatMode.RepeatOne)
            {
                _ = Task.Run(RewindCurrentTrackForRepeatOne);
                return;
            }

            _ = Task.Run(() => AdvanceOnTrackEnded(channel));

        }
        private void AdvanceOnTrackEnded(int channel)
        {
            lock (_audioStateLock)
            {
                try
                {
                    // check if the current stream is still the same as the one that ended
                    if (_currentStream != channel) return;
                    if (_playbackState == PlaybackState.Stopped) return;

                    var nextItem = _queue.Next();
                    if (nextItem is null)
                    {
                        Stop();
                        return;
                    }
                    int adoptedSteam = AcquireNextStream(nextItem);
                    if (adoptedSteam == 0)
                    {
                        StartPlaybackOfCurrent();
                        return;
                    }

                    int endedStream = _currentStream;
                    _currentStream = adoptedSteam;

                    if (endedStream != 0)
                    {
                        _audioEngine.DetachTrack(endedStream);
                        FreeStream(endedStream);
                    }

                    InstallStreamOnMixer(nextItem, _currentStream);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error during automated track transition");
                }
            }
        }

        private void RewindCurrentTrackForRepeatOne()
        {
            lock (_audioStateLock)
            {
                if (_currentStream == 0) return;
                _audioEngine.SetPosition(_currentStream, 0.0);
                PositionChanged?.Invoke(this, 0.0);
                //ResetPlayedTracking();
                //ArmPlayedSync(_currentStream);
                EnsureListenBegun();
                ArmPreloadSync();
            }
        }
        private int AcquireNextStream(PlaybackQueueItem item)
        {

            lock (_audioStateLock)
            {
                if (_preloadedStream != 0 && _preloadedQueueItem is not null && ReferenceEquals(_preloadedQueueItem, item))
                {
                    int adopted = _preloadedStream;
                    _preloadedStream = 0;
                    _preloadedQueueItem = null;
                    return adopted;
                }
            }
            if (!_queueItemResolver.TryResolve(item, out var resolved))
            {
                _logger.LogWarning("Failed to resolve playback source for next queue item");
                return 0;
            }

            int stream = resolved.Kind switch
            {
                PlaybackSourceKind.LocalFile => _audioEngine.CreateDecodeStream(resolved.Input),
                PlaybackSourceKind.RemoteUrl => _audioEngine.CreateDecodeStreamFromUrl(resolved.Input),
                _ => 0
            };

            return stream;
        }

        private void InstallStreamOnMixer(PlaybackQueueItem item, int stream)
        {
            // real sample rate of the stream, if available
            int actualStreamRate = _audioEngine.GetStreamFormat(stream).SampleRate;
            int requiredRate = GetRequiredMixerRate(stream, item);

            int previousMixerRate = _audioEngine.CurrentMixerSampleRate;

            if (TryPrepareStream(
                stream,
                requiredRate,
                previousMixerRate,
                out var mixerRecreated))
            {
                CompletePreparedStream(
                    stream,
                    autoplay: true,
                    mixerRecreated,
                    raiseTrackChanged: false,
                    trackReference: null);

                return;
            }
            _logger.LogWarning("Failed to prepare preloaded stream for playback, rebuilding...");
            FreeStream(stream);
            _currentStream = 0;
            StartPlaybackOfCurrent();
        }

        private void ArmPreloadSync(int? stream = null)
        {
            int target = stream ?? _currentStream;
            if (target == 0) return;

            double duration = _audioEngine.GetDuration(target);
            _currentTrackDuration = duration;
            const double preloadLeadSeconds = 1.00; // preload the next track 2 seconds before the end of the current track
            if (duration > preloadLeadSeconds)
            {
                _audioEngine.SetPositionSync(target, duration - preloadLeadSeconds, _preloadSync);
            }
        }

        private void OnPreloadSync(int handle, int channel, int data, IntPtr user)
        {
            if (RepeatMode == RepeatMode.RepeatOne) return;
            if (channel != _currentStream) return;

            _ = Task.Run(PreloadNextTrack);
        }

        private async Task PreloadNextTrack()
        {
            try
            {
                PlaybackQueueItem? nextItem;
                lock (_audioStateLock)
                {
                    nextItem = _queue.PeekNext();
                    if (nextItem is null) return;
                    if (_preloadedQueueItem is not null && ReferenceEquals(_preloadedQueueItem, nextItem)) return;
                }

                if (!_queueItemResolver.TryResolve(nextItem, out var resolvedNext))
                {
                    _logger.LogWarning("Failed to resolve playback source for next queue item during preload");
                    return;
                }
                int nextStream = resolvedNext.Kind switch
                {
                    PlaybackSourceKind.LocalFile => _audioEngine.CreateDecodeStream(resolvedNext.Input),
                    PlaybackSourceKind.RemoteUrl => _audioEngine.CreateDecodeStreamFromUrl(resolvedNext.Input),
                    _ => 0
                };
                if (nextStream == 0)
                {
                    var err = _audioEngine.GetLastError();
                    _logger.LogWarning("Failed to create decode stream for next queue item during preload, error code: {ErrorCode}", err);
                    return;
                }

                // revalidate
                lock (_audioStateLock)
                {
                    var currentNext = _queue.PeekNext();
                    if (currentNext is null || !ReferenceEquals(currentNext, nextItem))
                    {
                        FreeStream(nextStream);
                        return;
                    }
                    if (_preloadedStream != 0)
                    {
                        FreeStream(_preloadedStream);
                        _preloadedStream = 0;
                        _preloadedQueueItem = null;
                    }
                    _preloadedStream = nextStream;
                    _preloadedQueueItem = nextItem;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Preload of next track failed");
            }
        }

        private void FreeStream(int streamHandle)
        {
            if (streamHandle != 0)
            {
                _audioEngine.Free(streamHandle);
            }
        }

        private int[] CreateQueueSnapshot()
        {
            return _queue.Items.Count == 0
                ? Array.Empty<int>()
                : _queue.Items.Select(item => item.LibraryId ?? 0).ToArray();
        }

        public async Task<float[]> GetWaveformAsync(int trackId, int dataPoints, CancellationToken ct = default)
        {
            dataPoints = dataPoints <= 0 ? 0 : Math.Clamp(dataPoints, 1, MaxWaveformDataPoints);

            if (trackId <= 0 || dataPoints <= 0)
                return [];

            var track = _library.Tracks.FirstOrDefault(t => t.Id == trackId);
            if (track is null || string.IsNullOrWhiteSpace(track.Path))
                return [];

            var task = GetOrStartWaveformDecode(track.Id, track.Path, dataPoints);

            return await task.WaitAsync(ct).ConfigureAwait(false);
        }

        private Task<float[]> GetOrStartWaveformDecode(int trackId, string path, int dataPoints)
        {
            var key = new WaveformCacheKey(trackId, dataPoints);

            lock (_waveformCacheLock)
            {
                if (_waveformCache.TryGetValue(key, out var cached))
                {
                    TouchWaveformCacheEntry(key);
                    return Task.FromResult(cached);
                }

                if (_waveformTasks.TryGetValue(key, out var running))
                    return running.Value;

                var lazy = new Lazy<Task<float[]>>(
                    () => DecodeWaveformAsync(key, path),
                    LazyThreadSafetyMode.ExecutionAndPublication);

                _waveformTasks[key] = lazy;
                return lazy.Value;
            }
        }

        private async Task<float[]> DecodeWaveformAsync(WaveformCacheKey key, string path)
        {
            try
            {
                var data = await AudioEngine
                    .GetWaveFromDataAsync(path, key.DataPoints, _waveformLifetime.Token)
                    .ConfigureAwait(false);

                if (data.Length == 0)
                    return [];

                CacheWaveform(key.TrackId, key.DataPoints, data);
                return data;
            }
            finally
            {
                lock (_waveformCacheLock)
                {
                    _waveformTasks.Remove(key);
                }
            }
        }

        private void CacheWaveform(int trackId, int dataPoints, float[] data)
        {
            if (trackId <= 0 || dataPoints <= 0 || data.Length == 0) return;

            var key = new WaveformCacheKey(trackId, dataPoints);

            lock (_waveformCacheLock)
            {
                _waveformCache[key] = data;

                if (!_waveformCacheNodes.ContainsKey(key))
                    _waveformCacheNodes[key] = _waveformCacheLru.AddLast(key);
                else
                    TouchWaveformCacheEntry(key);

                while (_waveformCache.Count > MaxWaveformCacheEntries)
                {
                    var oldest = _waveformCacheLru.First;
                    if (oldest is null) break;

                    _waveformCacheLru.RemoveFirst();
                    _waveformCacheNodes.Remove(oldest.Value);
                    _waveformCache.Remove(oldest.Value);
                }
            }

        }
        private void TouchWaveformCacheEntry(WaveformCacheKey key)
        {
            if (!_waveformCacheNodes.TryGetValue(key, out var node))
            {
                _waveformCacheNodes[key] = _waveformCacheLru.AddLast(key);
                return;
            }

            if (!ReferenceEquals(_waveformCacheLru.Last, node))
            {
                _waveformCacheLru.Remove(node);
                _waveformCacheLru.AddLast(node);
            }
        }
        private double GetEffectivePosition()
        {
            if (_currentStream == 0)
                return 0.0;

            if (_playbackState != PlaybackState.Playing)
                return _trackedPositon;

            return _trackedPositon + (DateTime.UtcNow - _trackedPositionUtc).TotalSeconds;
        }
        private bool RebuildCurrentStreamAt(double targetSeconds)
        {
            var item = _queue.CurrentItem;
            if (item == null) return false;
            if (!_queueItemResolver.TryResolve(item, out var resolved))
                return false;
            bool wasPlaying = IsPlaying;

            int oldStream;
            lock (_audioStateLock)
            {
                oldStream = _currentStream;
                _currentStream = 0;
            }
            if (oldStream != 0)
            {
                _audioEngine.DetachTrack(oldStream);
                FreeStream(oldStream);
            }

            int newStream = resolved.Kind switch
            {
                PlaybackSourceKind.LocalFile => _audioEngine.CreateDecodeStream(resolved.Input),
                PlaybackSourceKind.RemoteUrl => _audioEngine.CreateDecodeStreamFromUrl(resolved.Input),
                _ => 0
            };
            if (newStream == 0) return false;

            lock (_audioStateLock)
            {
                _currentStream = newStream;
            }

            _audioEngine.SetVolume(_currentStream, _userSettings.Playback.PreferredVolume);
            var (actualRate, _) = _audioEngine.GetStreamFormat(_currentStream);
            _audioEngine.PrepareTrack(_currentStream, GetRequiredMixerRate(_currentStream, item));
            _audioEngine.SetEndCallback(_currentStream, _endCallback, false);
            ArmPreloadSync();
            var target = Math.Clamp(targetSeconds, 0.0, Duration);
            bool seekOk = _audioEngine.SetPosition(_currentStream, target);
            if (wasPlaying)
                _audioEngine.StartMixer();
            else
                _audioEngine.PauseMixer();
            if (!seekOk)
                return false;
            _trackedPositon = target;
            _trackedPositionUtc = DateTime.UtcNow;
            _dispatcher.Invoke(() => PositionChanged?.Invoke(this, target));
            return true;

        }
        private void NotifyQueueChanged()
        {
            var snapshot = CreateQueueSnapshot();
            _dispatcher.Invoke(() => QueueChanged?.Invoke(this, snapshot));
        }
        private void QueueOnQueueChanged(object? sender, EventArgs e)
        {
            NotifyQueueChanged();
        }
        private void QueueOnCurrentChanged(object? sender, EventArgs e)
        {
            UpdateSelectedTrackState();
        }
        private PlaybackQueueItem? CreateQueueItemFromTrackId(int trackId)
        {
            if (trackId <= 0) return null;
            var track = _library.Tracks.FirstOrDefault(t => t.Id == trackId);
            if (track == null) return null;
            return new PlaybackQueueItem
            {
                SourceType = QueueItemSourceType.LocalFile,
                Source = track.Path,
                DisplayTitle = track.Title,
                LibraryId = track.Id,
                ExternalId = track.ExternalId
            };
        }
        public void Dispose()
        {
            if (_disposed) return;

            FinishCurrentListen();
            _disposed = true;

            _queue.QueueChanged -= QueueOnQueueChanged;
            _queue.CurrentChanged -= QueueOnCurrentChanged;

            Stop(true);

            _waveformLifetime.Cancel();

            lock (_waveformCacheLock)
            {
                _waveformCache.Clear();
                _waveformCacheNodes.Clear();
                _waveformCacheLru.Clear();
                _waveformTasks.Clear();
            }

            _waveformLifetime.Dispose();

            _audioEngine.Dispose();
        }
    }

    public class QueuedTrack
    {
        public int TrackId { get; set; }
        public string FilePath { get; set; } = string.Empty;
    }
    public class SampleRateChangedEventArgs
    {
        public SampleRatePreference PreferedSampleRate { get; set; }
        public int EffectiveSampleRate { get; set; }
    }
}
