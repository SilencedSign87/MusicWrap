
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;

namespace MusicWrap.UI.Shaders
{
    public sealed class FluidBackdropEffect : ShaderEffect
    {
        private const double TargetFps = 30.0;

        private static readonly TimeSpan FrameInterval =
            TimeSpan.FromSeconds(1.0 / TargetFps);

        private static readonly PixelShader FluidShader = new()
        {
            UriSource = new Uri(
                "pack://application:,,,/Shaders/AmbientBackdrop.ps",
                UriKind.Absolute)
        };

        private static readonly Random Random = new();

        private bool _isAnimating;
        private bool _hasRenderStart;

        private TimeSpan _animationStart;
        private TimeSpan _lastUpdate;

        private double _animationDuration;

        private EventHandler? _renderingHandler;

        #region Dependency Properties

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty(
                nameof(Input),
                typeof(FluidBackdropEffect),
                0);

        public Brush Input
        {
            get => (Brush)GetValue(InputProperty);
            set => SetValue(InputProperty, value);
        }

        public static readonly DependencyProperty TimeProperty =
            DependencyProperty.Register(
                nameof(Time),
                typeof(double),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    0.0,
                    PixelShaderConstantCallback(0)));

        public double Time
        {
            get => (double)GetValue(TimeProperty);
            set => SetValue(TimeProperty, value);
        }

        public static readonly DependencyProperty StrengthProperty =
            DependencyProperty.Register(
                nameof(Strength),
                typeof(double),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    0.65,
                    PixelShaderConstantCallback(1)));

        public double Strength
        {
            get => (double)GetValue(StrengthProperty);
            set => SetValue(StrengthProperty, value);
        }

        public static readonly DependencyProperty TintColorProperty =
            DependencyProperty.Register(
                nameof(TintColor),
                typeof(Color),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    Colors.Transparent,
                    PixelShaderConstantCallback(2)));

        public Color TintColor
        {
            get => (Color)GetValue(TintColorProperty);
            set => SetValue(TintColorProperty, value);
        }

        public static readonly DependencyProperty TintOpacityProperty =
            DependencyProperty.Register(
                nameof(TintOpacity),
                typeof(double),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    0.8,
                    PixelShaderConstantCallback(3)));

        public double TintOpacity
        {
            get => (double)GetValue(TintOpacityProperty);
            set => SetValue(TintOpacityProperty, value);
        }

        public static readonly DependencyProperty NoiseOpacityProperty =
            DependencyProperty.Register(
                nameof(NoiseOpacity),
                typeof(double),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    0.075,
                    PixelShaderConstantCallback(4)));

        public double NoiseOpacity
        {
            get => (double)GetValue(NoiseOpacityProperty);
            set => SetValue(NoiseOpacityProperty, value);
        }

        public static readonly DependencyProperty SeedsProperty =
            DependencyProperty.Register(
                nameof(Seeds),
                typeof(Point4D),
                typeof(FluidBackdropEffect),
                new UIPropertyMetadata(
                    new Point4D(0.0, 0.0, 0.0, 0.0),
                    PixelShaderConstantCallback(5)));

        public Point4D Seeds
        {
            get => (Point4D)GetValue(SeedsProperty);
            set => SetValue(SeedsProperty, value);
        }

        #endregion

        public FluidBackdropEffect()
        {
            PixelShader = FluidShader;

            UpdateShaderValue(InputProperty);
            UpdateShaderValue(TimeProperty);
            UpdateShaderValue(StrengthProperty);
            UpdateShaderValue(TintColorProperty);
            UpdateShaderValue(TintOpacityProperty);
            UpdateShaderValue(NoiseOpacityProperty);
            UpdateShaderValue(SeedsProperty);
        }

        public void StartAnimation()
        {
            StopAnimation();

            double duration;
            Point4D seeds;

            lock (Random)
            {
                duration = Random.NextDouble() * 60.0 + 30.0;

                seeds = new Point4D(
                    Random.NextDouble(),
                    Random.NextDouble(),
                    Random.NextDouble(),
                    0.0);
            }

            SetCurrentValue(SeedsProperty, seeds);

            _animationDuration = duration;
            _hasRenderStart = false;
            _isAnimating = true;

            SetCurrentValue(TimeProperty, 0.0);

            _renderingHandler = OnRendering;

            CompositionTarget.Rendering += _renderingHandler;
        }

        public void StopAnimation()
        {
            if (_renderingHandler != null)
            {
                CompositionTarget.Rendering -= _renderingHandler;
                _renderingHandler = null;
            }

            _isAnimating = false;
            _hasRenderStart = false;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            if (!_isAnimating)
                return;

            var now = ((RenderingEventArgs)e).RenderingTime;

            if (!_hasRenderStart)
            {
                _animationStart = now;
                _lastUpdate = now - FrameInterval;
                _hasRenderStart = true;
            }

            if (now - _lastUpdate < FrameInterval)
                return;

            _lastUpdate = now;

            double elapsed =
                (now - _animationStart).TotalSeconds;

            double progress =
                (elapsed / _animationDuration) % 2.0;

            double time = progress <= 1.0
                ? progress
                : 2.0 - progress;

            SetCurrentValue(TimeProperty, time);
        }
    }
}
