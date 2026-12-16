using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MusicWrap.UI.Controls
{
    /// <summary>
    /// Lógica de interacción para IsPlayingIcon.xaml
    /// </summary>
    public partial class PlayingIcon : UserControl
    {
        private readonly Random _random = new();

        #region Dependency Properties

        public int BarCount
        {
            get => (int)GetValue(BarCountProperty);
            set => SetValue(BarCountProperty, value);
        }

        public static readonly DependencyProperty BarCountProperty =
            DependencyProperty.Register(
                nameof(BarCount),
                typeof(int),
                typeof(PlayingIcon),
                new FrameworkPropertyMetadata(
                    5,
                    FrameworkPropertyMetadataOptions.AffectsRender,
                    OnBarCountChanged));

        public bool Animate
        {
            get => (bool)GetValue(AnimateProperty);
            set => SetValue(AnimateProperty, value);
        }

        public static readonly DependencyProperty AnimateProperty =
            DependencyProperty.Register(
                nameof(Animate),
                typeof(bool),
                typeof(PlayingIcon),
                new FrameworkPropertyMetadata(
                    true,
                    FrameworkPropertyMetadataOptions.AffectsRender,
                    OnAnimateChanged));

        #endregion

        public PlayingIcon()
        {
            InitializeComponent();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        private static void OnBarCountChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            if (d is PlayingIcon icon && icon.IsLoaded)
                icon.CreateBars();
        }

        private static void OnAnimateChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            if (d is PlayingIcon icon && icon.IsLoaded)
                icon.CreateBars();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            CreateBars();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopAnimations();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (IsLoaded)
                CreateBars();
        }

        private void CreateBars()
        {
            StopAnimations();

            Bars.Children.Clear();

            if (ActualWidth <= 0 || ActualHeight <= 0 || BarCount <= 0)
                return;

            double barWidth = (2 * ActualWidth) / (3 * BarCount - 1);
            double spacing = barWidth * 0.5;
            double maxHeight = ActualHeight;

            var foregroundBinding = new Binding(nameof(Foreground))
            {
                Source = this,
                Mode = BindingMode.OneWay
            };

            for (int i = 0; i < BarCount; i++)
            {
                var bar = new Border
                {
                    Width = barWidth,
                    Height = Animate ? maxHeight * 0.3 : barWidth,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = i == BarCount - 1
                        ? new Thickness(0)
                        : new Thickness(0, 0, spacing, 0)
                };

                bar.SetBinding(Border.BackgroundProperty, foregroundBinding);

                Bars.Children.Add(bar);

                if (Animate)
                    AnimateBar(bar, maxHeight);
            }
        }

        private void AnimateBar(Border bar, double maxHeight)
        {
            double[] heights = GenerateHeights(maxHeight);

            var animation = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromSeconds(
                    RandomBetween(1.2, 2.0)),

                RepeatBehavior = RepeatBehavior.Forever,

                BeginTime = TimeSpan.FromSeconds(
                    RandomBetween(0, 0.35))
            };

            // Generate animation
            animation.KeyFrames.Add(
                CreateKeyFrame(heights[0], 0.0));

            animation.KeyFrames.Add(
                CreateKeyFrame(heights[1], 0.28));

            animation.KeyFrames.Add(
                CreateKeyFrame(heights[2], 0.58));

            animation.KeyFrames.Add(
                CreateKeyFrame(heights[3], 0.82));

            animation.KeyFrames.Add(
                CreateKeyFrame(heights[0], 1.0));

            bar.Height = heights[0];

            bar.BeginAnimation(
                FrameworkElement.HeightProperty,
                animation);
        }

        private SplineDoubleKeyFrame CreateKeyFrame(
            double value,
            double keyTime)
        {
            return new SplineDoubleKeyFrame(
                value,
                KeyTime.FromPercent(keyTime))
            {
                KeySpline = new KeySpline(0.4, 0.0, 0.2, 1.0)
            };
        }

        private double[] GenerateHeights(double maxHeight)
        {
            double min = maxHeight * 0.10;
            double max = maxHeight * 0.95;

            return [
                RandomBetween(min, max),
                RandomBetween(min, max),
                RandomBetween(min, max),
                RandomBetween(min, max),
                ];
        }

        private double RandomNearby(
            double current,
            double min,
            double max,
            double variation)
        {
            double lower = Math.Max(min, current - variation);
            double upper = Math.Min(max, current + variation);

            return RandomBetween(lower, upper);
        }

        private double RandomBetween(double min, double max)
        {
            return min + _random.NextDouble() * (max - min);
        }

        private void StopAnimations()
        {
            foreach (var child in Bars.Children)
            {
                if (child is Border bar)
                {
                    bar.BeginAnimation(
                        FrameworkElement.HeightProperty,
                        null);
                }
            }
        }
    }
}
