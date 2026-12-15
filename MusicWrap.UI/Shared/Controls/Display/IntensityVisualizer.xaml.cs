using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Playback;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MusicWrap.UI.Controls
{
    public partial class IntensityVisualizer : UserControl
    {
        private readonly MusicPlayerService _musicPlayerService;
        private readonly DispatcherTimer _timer;

        private bool _isHooked;
        private int TargetFPS = 30;
        private int FrameInterval => 1000 / TargetFPS;

        // Tunning
        private const float Sensitivity = 8f;
        private const float InputFilterTau = 0.05f;
        private const float NoiseFloor = 0.01f;
        private const float AttackTime = 0.035f;
        private const float ReleaseTime = 0.18f;
        private const float MaxDeltaTime = 0.05f;

        // State
        private float _filteredL, _filteredR;
        private float _prevL, _prevR;
        private float _heightL, _heightR;

        private long _lastTick = Stopwatch.GetTimestamp();


        public IntensityVisualizer()
        {
            InitializeComponent();
            _musicPlayerService = App.Services.GetRequiredService<MusicPlayerService>();
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(FrameInterval)
            };

            UpdateBarLayout();

            Loaded += IntensityVisualizer_Loaded;
            Unloaded += IntensityVisualizer_Unloaded;
            IsVisibleChanged += IntensityVisualizer_IsVisibleChanged;
        }

        #region Dependencies


        public int Separation
        {
            get { return (int)GetValue(SeparationProperty); }
            set { SetValue(SeparationProperty, value); }
        }

        public static readonly DependencyProperty SeparationProperty =
            DependencyProperty.Register(nameof(Separation), typeof(int), typeof(IntensityVisualizer), new PropertyMetadata(8));



        public IntensityVisualizerMode Mode
        {
            get { return (IntensityVisualizerMode)GetValue(ModeProperty); }
            set { SetValue(ModeProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Mode.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty ModeProperty =
            DependencyProperty.Register(nameof(Mode), typeof(IntensityVisualizerMode), typeof(IntensityVisualizer), new PropertyMetadata(IntensityVisualizerMode.Stereo, OnModeChanged));

        private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is IntensityVisualizer visualizer)
            {
                visualizer.UpdateBarLayout();
            }
        }

        #endregion

        #region LifeCycle
        private void IntensityVisualizer_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (IsVisible)
            {
                HookEvents();
                StartTimer();
            }
            else
            {
                StopTimer();
                UnhookEvents();
            }
        }
        private void IntensityVisualizer_Loaded(object sender, RoutedEventArgs e)
        {
            HookEvents();
            if (IsVisible) StartTimer();
        }

        private void IntensityVisualizer_Unloaded(object sender, RoutedEventArgs e)
        {
            StopTimer();
            UnhookEvents();
        }
        #endregion
        #region Internal
        private void HookEvents()
        {
            if (_isHooked) return;
            _timer.Tick += OnTimerTick;
            _isHooked = true;
        }

        private void UnhookEvents()
        {
            if (!_isHooked) return;
            _timer.Tick -= OnTimerTick;
            _isHooked = false;
        }

        private void StartTimer()
        {
            _lastTick = Stopwatch.GetTimestamp();
            _timer.Start();
        }

        private void StopTimer() => _timer.Stop();

        private void OnTimerTick(object? sender, EventArgs e)
        {
            long now = Stopwatch.GetTimestamp();
            float dt = (float)((now - _lastTick) / (double)Stopwatch.Frequency);
            _lastTick = now;

            dt = Math.Clamp(dt, 0.001f, MaxDeltaTime);

            if (_musicPlayerService.IsPlaying)
            {
                var (left, right) = _musicPlayerService.GetCurrentLevels();
                UpdateVisuals(left, right, dt);
            }
            else
            {
                UpdateVisuals(0f, 0f, dt);
            }
        }
        #endregion
        #region Rendering
        private void UpdateVisuals(float left, float right, float dt)
        {
            float a = 1f - MathF.Exp(-dt / InputFilterTau);
            _filteredL += (left - _filteredL) * a;
            _filteredR += (right - _filteredR) * a;

            float dL = Math.Max(0f, _filteredL - _prevL);
            float dR = Math.Max(0f, _filteredR - _prevR);
            _prevL = _filteredL;
            _prevR = _filteredR;

            float targetL = Math.Clamp((dL - NoiseFloor) * Sensitivity, 0f, 1f);
            float targetR = Math.Clamp((dR - NoiseFloor) * Sensitivity, 0f, 1f);

            _heightL = Smooth(_heightL, targetL, dt);
            _heightR = Smooth(_heightR, targetR, dt);

            Render();
        }

        private void Render()
        {
            float h = (float)ActualHeight;
            float l = Math.Clamp(_heightL, 0f, 1f);
            float r = Math.Clamp(_heightR, 0f, 1f);

            if (Mode == IntensityVisualizerMode.Stereo)
            {
                LeftBar.Height = l * h;
                RightBar.Height = r * h;
            }
            else
            {
                float v = Mode switch
                {
                    IntensityVisualizerMode.Left => l,
                    IntensityVisualizerMode.Right => r,
                    _ => (l + r) * 0.5f // Mono
                };
                LeftBar.Height = v * h;
            }
        }
        private void UpdateBarLayout()
        {
            if (LeftBar is null || RightBar is null) return;

            if (Mode == IntensityVisualizerMode.Stereo)
            {
                Grid.SetColumn(LeftBar, 0);
                Grid.SetColumnSpan(LeftBar, 1);
                RightBar.Visibility = Visibility.Visible;
            }
            else
            {
                Grid.SetColumn(LeftBar, 0);
                Grid.SetColumnSpan(LeftBar, 3);
                RightBar.Visibility = Visibility.Collapsed;
            }
        }

        private float Smooth(float current, float target, float dt)
        {
            float time = target > current ? AttackTime : ReleaseTime;
            float factor = 1f - MathF.Exp(-dt / time);
            return current + (target - current) * factor;
        }
        #endregion

    }

    public enum IntensityVisualizerMode
    {
        Stereo,
        Left,
        Right,
        Mono
    }

}
