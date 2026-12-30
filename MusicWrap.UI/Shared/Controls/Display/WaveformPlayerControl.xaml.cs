using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Playback;
using MusicWrap.Data.Helpers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MusicWrap.UI.Controls
{
    public partial class WaveformPlayerControl : UserControl
    {
        // Services
        private readonly MusicPlayerService _musicService;

        // Data
        private float[] _waveformData = Array.Empty<float>();

        // State
        private double _duration = 0;
        private bool _isPlaying = false;
        private bool _isDragging = false;
        private UIElement? _dragCaptureElement;

        // clock
        private Storyboard? _progressStoryboard;
        private double _clockDuration = 0;
        private double _animatedPosition = 0;
        private int _lastFormattedSecond = -1;

        private CancellationTokenSource? _waveformCts;
        private int _loadedTrackId;
        private int _loadedPoints;
        private int _requestedTrackId;
        private int _requestedPoints;


        public WaveformPlayerControl()
        {
            InitializeComponent();
            _musicService = App.Services.GetRequiredService<MusicPlayerService>();

            Loaded += WaveformPlayerControl_Loaded;
            Unloaded += WaveformPlayerControl_Unloaded;
        }

        #region Dependency Properties

        private static readonly DependencyPropertyKey FormattedPositionPropertyKey =
          DependencyProperty.RegisterReadOnly(nameof(FormattedPosition), typeof(string), typeof(WaveformPlayerControl),
              new PropertyMetadata("0:00"));
        public string FormattedPosition => (string)GetValue(FormattedPositionPropertyKey.DependencyProperty);



        private static readonly DependencyPropertyKey FormattedDurationPropertyKey =
            DependencyProperty.RegisterReadOnly(nameof(FormattedDuration), typeof(string), typeof(WaveformPlayerControl),
                new PropertyMetadata("0:00"));
        public string FormattedDuration => (string)GetValue(FormattedDurationPropertyKey.DependencyProperty);



        public int WavePoints
        {
            get { return (int)GetValue(WavePointsProperty); }
            set { SetValue(WavePointsProperty, value); }
        }
        public static readonly DependencyProperty WavePointsProperty =
            DependencyProperty.Register(nameof(WavePoints), typeof(int), typeof(WaveformPlayerControl), new PropertyMetadata(0, OnWaveformSourceChanged));



        public WaveformPlayerRenderMode RenderMode
        {
            get { return (WaveformPlayerRenderMode)GetValue(RenderModeProperty); }
            set { SetValue(RenderModeProperty, value); }
        }
        public static readonly DependencyProperty RenderModeProperty =
            DependencyProperty.Register(nameof(RenderMode), typeof(WaveformPlayerRenderMode), typeof(WaveformPlayerControl), new PropertyMetadata(WaveformPlayerRenderMode.Continuous, OnWaveformSourceChanged));



        public bool MirrorRender
        {
            get { return (bool)GetValue(MirrorRenderProperty); }
            set { SetValue(MirrorRenderProperty, value); }
        }
        public static readonly DependencyProperty MirrorRenderProperty =
            DependencyProperty.Register(nameof(MirrorRender), typeof(bool), typeof(WaveformPlayerControl), new PropertyMetadata(true, OnVisualChanged));

        private static readonly DependencyProperty AnimatedPositionProperty =
           DependencyProperty.Register(
                "AnimatedPosition",
               typeof(double),
               typeof(WaveformPlayerControl),
               new PropertyMetadata(0.0, OnAnimatedPositionChanged));

        private static void OnAnimatedPositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((WaveformPlayerControl)d).HandleAnimatedPosition((double)e.NewValue);



        private static void OnWaveformSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((WaveformPlayerControl)d).Refreshwaveform();
        private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (WaveformPlayerControl)d;
            if (!control.IsLoaded) return;
            control.DrawWaveform();
            control.UpdateProgressVisual(control._animatedPosition);
        }
        #endregion

        #region Lifecycle

        private void WaveformPlayerControl_Loaded(object sender, RoutedEventArgs e)
        {
            _musicService.PositionChanged += OnServicePositionChanged;
            _musicService.TrackChanged += OnServiceTrackChanged;
            _musicService.PlaybackStateChanged += OnServicePlaybackStateChanged;

            _duration = _musicService.Duration;
            _isPlaying = _musicService.IsPlaying;

            SyncClockToEngine(_musicService.CurrentPosition);
            Refreshwaveform();
            UpdateFormattedDuration();
        }

        private void WaveformPlayerControl_Unloaded(object sender, RoutedEventArgs e)
        {
            StopProgressClock();

            _musicService.PositionChanged -= OnServicePositionChanged;
            _musicService.TrackChanged -= OnServiceTrackChanged;
            _musicService.PlaybackStateChanged -= OnServicePlaybackStateChanged;


            CancelWaveformRequest();
            _waveformData = [];
            _loadedTrackId = 0;
            _loadedPoints = 0;
        }

        #endregion

        #region Service Events
        private void OnServicePositionChanged(object? sender, double position)
        {
            Dispatcher.Invoke(() => SyncClockToEngine(position));
        }
        private void OnServiceTrackChanged(object? sender, string e)
        {
            Dispatcher.Invoke(() =>
            {
                _duration = _musicService.Duration;
                _isPlaying = _musicService.IsPlaying;

                SyncClockToEngine(0);
                Refreshwaveform();
                UpdateFormattedDuration();
            });
        }

        private void Refreshwaveform()
        {
            if (!IsLoaded) return;

            int trackId = _musicService.CurrentTrackId;
            int points = WavePoints;

            bool wantsWave =
                RenderMode != WaveformPlayerRenderMode.None &&
                points > 0 &&
                trackId > 0;

            if (!wantsWave)
            {
                CancelWaveformRequest();
                _waveformData = [];
                _loadedTrackId = 0;
                _loadedPoints = 0;
                DrawWaveform();
                return;
            }

            if (_waveformData.Length > 0 &&
                _loadedTrackId == trackId &&
                _loadedPoints == points)
            {
                DrawWaveform();
                return;
            }

            // instant fallback
            _waveformData = CreateFlatWaveform(points);
            _loadedTrackId = 0;
            _loadedPoints = 0;
            DrawWaveform();

            if (_waveformCts is not null && _requestedTrackId == trackId && _requestedPoints == points)
            {
                return;
            }

            CancelWaveformRequest();

            // request new waveform
            var cts = new CancellationTokenSource();
            _waveformCts = cts;
            _requestedTrackId = trackId;
            _requestedPoints = points;

            _ = LoadWaveformAsync(trackId, points, cts);
        }
        private async Task LoadWaveformAsync(int trackId, int points, CancellationTokenSource cts)
        {
            try
            {
                var data = await _musicService.GetWaveformAsync(trackId, points, cts.Token);

                if (cts.Token.IsCancellationRequested || trackId != _musicService.CurrentTrackId)
                    return;

                _waveformData = data;
                _loadedTrackId = trackId;
                _loadedPoints = points;
                DrawWaveform();
            }
            catch (OperationCanceledException)
            {

            }
            finally
            {
                if (ReferenceEquals(_waveformCts, cts))
                    _waveformCts = null;

                cts.Dispose();
            }
        }

        private void OnServicePlaybackStateChanged(object? sender, ManagedBass.PlaybackState state)
        {
            Dispatcher.Invoke(() =>
            {
                _isPlaying = state == ManagedBass.PlaybackState.Playing;
                SyncClockToEngine(_musicService.CurrentPosition);
            });
        }
        #endregion

        #region Progress Clock
        private void HandleAnimatedPosition(double seconds)
        {
            _animatedPosition = seconds;

            if (_isDragging) return;

            int whole = (int)seconds;
            if (whole != _lastFormattedSecond)
            {
                _lastFormattedSecond = whole;
                UpdateFormattedPosition(seconds);
            }

            UpdateProgressVisual(seconds);
        }

        private void SyncClockToEngine(double enginePosition)
        {
            double target = Math.Clamp(enginePosition, 0, _duration);

            if (!IsLoaded || _duration <= 0)
            {
                ShowProgress(target);
                return;
            }

            bool recreate =
                _progressStoryboard is null ||
                _clockDuration != _duration ||
                _progressStoryboard.GetCurrentState(this) is ClockState.Filling or ClockState.Stopped;

            if (recreate)
            {
                StopProgressClock();

                var animation = new DoubleAnimation
                {
                    From = 0,
                    To = _duration,
                    Duration = TimeSpan.FromSeconds(_duration),
                    FillBehavior = FillBehavior.HoldEnd
                };

                Storyboard.SetTarget(animation, this);
                Storyboard.SetTargetProperty(animation, new PropertyPath(AnimatedPositionProperty));

                _progressStoryboard = new Storyboard();
                _progressStoryboard.Children.Add(animation);
                _clockDuration = _duration;

                _progressStoryboard.Begin(this, isControllable: true);
            }

            _progressStoryboard?.Pause(this);
            _progressStoryboard?.Seek(this, TimeSpan.FromSeconds(target), TimeSeekOrigin.BeginTime);
            if (_isPlaying)
                _progressStoryboard?.Resume(this);

            ShowProgress(target);
        }

        private void ShowProgress(double seconds)
        {
            _animatedPosition = seconds;

            if (_isDragging) return;

            _lastFormattedSecond = (int)seconds;
            UpdateProgressVisual(seconds);
            UpdateFormattedPosition(seconds);
        }

        private void StopProgressClock()
        {
            var storyboard = _progressStoryboard;
            _progressStoryboard = null;
            _clockDuration = 0;

            storyboard?.Stop(this);
        }

        #endregion

        private void CancelWaveformRequest()
        {
            var cts = _waveformCts;
            _waveformCts = null;
            if (cts is null) return;

            cts.Cancel();
            cts.Dispose();
        }

        #region Rendering

        private void DrawWaveform()
        {
            double width = WaveformContainer.ActualWidth;
            double height = WaveformContainer.ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            if (RenderMode == WaveformPlayerRenderMode.None)
            {
                var track = BuildPillGeometry(width, height);
                PathBackground.Data = track;
                PathForeground.Data = track;
                UpdateProgressVisual(_animatedPosition);
                return;
            }

            Geometry? geometry = RenderMode switch
            {
                WaveformPlayerRenderMode.Continuous => BuildContinuousGeometry(width, height),
                WaveformPlayerRenderMode.Discrete => BuildDiscreteGeometry(width, height),
                _ => null,
            };

            PathBackground.Data = geometry;
            PathForeground.Data = geometry;

            if (geometry is null)
            {
                PositionThumb.Visibility = Visibility.Collapsed;
                return;
            }

            UpdateProgressVisual(_animatedPosition);

        }

        private Geometry BuildPillGeometry(double width, double height)
        {
            var geometry = new RectangleGeometry(
                    new Rect(0, 0, width, height),
                    height / 2,
                    height / 2);

            geometry.Freeze();
            return geometry;
        }

        private Geometry? BuildDiscreteGeometry(double width, double height)
        {
            var data = _waveformData;
            int count = data.Length;
            if (count == 0) return null;

            double slot = width / count;
            double barWidth = Math.Max(1.0, slot * 0.6);
            double offset = (slot - barWidth) / 2;
            double baseY = MirrorRender ? height / 2 : height;
            double maxAmplitude = MirrorRender ? height / 2 : height;
            double radius = barWidth / 2;

            var geometry = new StreamGeometry();

            using (var ctx = geometry.Open())
            {
                for (int i = 0; i < count; i++)
                {
                    double x = i * slot + offset;
                    double amp = Math.Max(data[i] * maxAmplitude, 0.5);

                    double top = baseY - amp;
                    double bottom = MirrorRender ? baseY + amp : baseY;

                    AddRoundedBar(ctx, x, top, x + barWidth, bottom, radius,
                        roundTop: true,
                        roundBottom: MirrorRender);
                }
            }

            geometry.Freeze();
            return geometry;
        }

        private Geometry? BuildContinuousGeometry(double width, double height)
        {
            var data = _waveformData;
            int count = data.Length;
            if (count == 0) return null;

            double baseY = MirrorRender ? height / 2 : height;
            double maxAmplitude = MirrorRender ? height / 2 : height;

            if (count == 1)
            {
                double amp = Math.Max(data[0] * maxAmplitude, 0.5);
                var single = MirrorRender
                    ? new RectangleGeometry(new Rect(0, baseY - amp, width, amp * 2))
                    : new RectangleGeometry(new Rect(0, baseY - amp, width, amp));
                single.Freeze();
                return single;
            }

            double step = width / (count - 1);
            var geometry = new StreamGeometry();

            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(new Point(0, baseY), true, true);

                for (int i = 0; i < count; i++)
                {
                    double x = i * step;
                    double amp = Math.Max(data[i] * maxAmplitude, 0.5);
                    ctx.LineTo(new Point(x, baseY - amp), true, false);
                }

                if (MirrorRender)
                {
                    for (int i = count - 1; i >= 0; i--)
                    {
                        double x = i * step;
                        double amp = Math.Max(data[i] * maxAmplitude, 0.5);
                        ctx.LineTo(new Point(x, baseY + amp), true, false);
                    }
                }
                else
                {
                    ctx.LineTo(new Point(width, baseY), true, false);
                }
            }

            geometry.Freeze();
            return geometry;
        }

        private static void AddRoundedBar(
            StreamGeometryContext ctx,
            double left, double top, double right, double bottom,
            double radius, bool roundTop, bool roundBottom)
        {
            double maxR = Math.Min((right - left) / 2, (bottom - top) / 2);
            double r = Math.Max(0, Math.Min(radius, maxR));
            double rTop = roundTop ? r : 0;
            double rBottom = roundBottom ? r : 0;

            ctx.BeginFigure(new Point(left, top + rTop), true, true);

            // top-left corner
            if (rTop > 0)
                ctx.ArcTo(new Point(left + rTop, top), new Size(rTop, rTop), 0, false, SweepDirection.Clockwise, true, false);

            ctx.LineTo(new Point(right - rTop, top), true, false);

            // top-right corner
            if (rTop > 0)
                ctx.ArcTo(new Point(right, top + rTop), new Size(rTop, rTop), 0, false, SweepDirection.Clockwise, true, false);

            ctx.LineTo(new Point(right, bottom - rBottom), true, false);

            // bottom-right corner
            if (rBottom > 0)
                ctx.ArcTo(new Point(right - rBottom, bottom), new Size(rBottom, rBottom), 0, false, SweepDirection.Clockwise, true, false);

            ctx.LineTo(new Point(left + rBottom, bottom), true, false);

            // bottom-left corner
            if (rBottom > 0)
                ctx.ArcTo(new Point(left, bottom - rBottom), new Size(rBottom, rBottom), 0, false, SweepDirection.Clockwise, true, false);

            ctx.LineTo(new Point(left, top + rTop), true, false);
        }

        private static float[] CreateFlatWaveform(int points)
        {
            var data = new float[points];
            Array.Fill(data, 0.5f);
            return data;
        }

        private void UpdateProgressVisual(double currentPosition)
        {
            double width = WaveformContainer.ActualWidth;
            double height = WaveformContainer.ActualHeight;

            if (width <= 0 || height <= 0 || _duration <= 0)
            {
                ProgressClip.Rect = new Rect(0, 0, 0, 0);
                PositionThumb.Visibility = Visibility.Collapsed;
                return;
            }

            double percentage = Math.Clamp(currentPosition / _duration, 0, 1);
            double x = width * percentage;

            ProgressClip.Rect = new Rect(0, 0, x, height);

            PositionThumb.X1 = x;
            PositionThumb.X2 = x;
            PositionThumb.Y1 = 0;
            PositionThumb.Y2 = height;
            PositionThumb.Visibility = Visibility.Visible;
        }

        #endregion

        #region Mouse Events

        private void Rectangle_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && _duration > 0)
            {
                _isDragging = true;
                _dragCaptureElement = (UIElement)sender;
                _dragCaptureElement.CaptureMouse();

                Focus();
                Keyboard.Focus(this);

                double mousex = e.GetPosition(WaveformContainer).X;
                UpdateVisualFromMouse(mousex);
                UpdateSeekPopup(mousex);

                e.Handled = true;
            }
        }

        private void Rectangle_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging && e.LeftButton == MouseButtonState.Pressed)
            {
                double mousex = e.GetPosition(WaveformContainer).X;
                UpdateVisualFromMouse(mousex);
                UpdateSeekPopup(mousex);
            }
        }

        private void Rectangle_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging || e.ChangedButton != MouseButton.Left) return;

            _isDragging = false;
            HideSeekPopup();

            if (_dragCaptureElement is not null)
            {
                _dragCaptureElement.ReleaseMouseCapture();
                _dragCaptureElement = null;
            }

            double percentage = Math.Clamp(e.GetPosition(WaveformContainer).X / WaveformContainer.ActualWidth, 0, 1);
            double target = percentage * _duration;

            _musicService.Seek(target);

            ShowProgress(_animatedPosition);

            e.Handled = true;
        }

        private void Rectangle_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return;

            CancelSeek();
            e.Handled = true;

        }

        private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape when _isDragging:
                    CancelSeek();
                    e.Handled = true;
                    break;
                case Key.Up:
                case Key.Right:
                    {
                        double newPosition = Math.Min(_animatedPosition + 5, _duration);
                        _musicService.Seek(newPosition);
                        e.Handled = true;
                        break;
                    }

                case Key.Down:
                case Key.Left:
                    {
                        double newPosition = Math.Max(_animatedPosition - 5, 0);
                        _musicService.Seek(newPosition);
                        e.Handled = true;
                        break;
                    }
            }


        }

        private void UpdateVisualFromMouse(double mouseX)
        {
            double percentage = Math.Clamp(mouseX / WaveformContainer.ActualWidth, 0, 1);
            double visualPosition = percentage * _duration;
            UpdateProgressVisual(visualPosition); // update mask
        }
        #endregion

        #region Seek Popup

        private void UpdateSeekPopup(double mouseX)
        {
            if (_duration <= 0 || WaveformContainer.ActualWidth <= 0)
            {
                return;
            }

            double clampedX = Math.Clamp(mouseX, 0, WaveformContainer.ActualWidth);
            double percentage = clampedX / WaveformContainer.ActualWidth;
            double visualPosition = percentage * _duration;

            SeekPopupText.Text = FormatTime(visualPosition);

            SeekPopup.HorizontalOffset = clampedX + 19;
            SeekPopup.VerticalOffset = -34;
            SeekPopup.IsOpen = true;
        }

        private void HideSeekPopup()
        {
            SeekPopup.IsOpen = false;
        }

        private void CancelSeek()
        {
            if (!_isDragging) return;

            _isDragging = false;
            HideSeekPopup();

            if (_dragCaptureElement is not null)
            {
                _dragCaptureElement.ReleaseMouseCapture();
                _dragCaptureElement = null;
            }

            ShowProgress(_animatedPosition);
        }

        #endregion

        #region Loaded / Sizing
        private void WaveformContainer_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            DrawWaveform();
            UpdateProgressVisual(_animatedPosition);
        }
        #endregion

        #region Formatting

        private static string FormatTime(double seconds)
        {
            var ts = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return FormatHelpers.FormatDuration(ts);
        }
        private void UpdateFormattedPosition(double position)
        {
            SetValue(FormattedPositionPropertyKey, FormatTime(position));
        }
        private void UpdateFormattedDuration()
        {
            SetValue(FormattedDurationPropertyKey, FormatTime(_duration));
        }
        #endregion

    }
    #region Models
    public enum WaveformPlayerRenderMode
    {
        None, // 0
        Discrete, // 1
        Continuous, // 2
    }
    #endregion
}


