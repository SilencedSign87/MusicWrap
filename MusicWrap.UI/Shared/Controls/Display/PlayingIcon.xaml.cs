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

namespace MusicWrap.UI.Controls
{
    /// <summary>
    /// Lógica de interacción para IsPlayingIcon.xaml
    /// </summary>
    public partial class PlayingIcon : UserControl
    {
        private readonly Random _random = new();
        private readonly double _waveDuration;

        #region Dependency Properties

        public int BarCount
        {
            get { return (int)GetValue(BarCountProperty); }
            set { SetValue(BarCountProperty, value); }
        }

        public static readonly DependencyProperty BarCountProperty =
            DependencyProperty.Register(nameof(BarCount), typeof(int), typeof(PlayingIcon),
                new FrameworkPropertyMetadata(5, FrameworkPropertyMetadataOptions.AffectsRender, OnBarCountChanged));



        public bool Animate
        {
            get { return (bool)GetValue(AnimateProperty); }
            set { SetValue(AnimateProperty, value); }
        }

        // Using a DependencyProperty as the backing store for Animate.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty AnimateProperty =
            DependencyProperty.Register(nameof(Animate), typeof(bool), typeof(PlayingIcon),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, OnAnimateChanged));

        #endregion

        public PlayingIcon()
        {
            InitializeComponent();

            _waveDuration = RandomBetween(0.45, 0.75);

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        private static void OnBarCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PlayingIcon icon && icon.IsLoaded)
            {
                icon.CreateBars();
            }
        }
        private static void OnAnimateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PlayingIcon icon && icon.IsLoaded)
            {
                icon.CreateBars();
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (IsLoaded)
                CreateBars();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopAnimations();
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            CreateBars();
        }

        private void CreateBars()
        {
            StopAnimations();

            Bars.Children.Clear();

            if (ActualWidth <= 0 || ActualHeight <= 0)
                return;

            double barWidth = (2 * ActualWidth) / (3 * BarCount - 1);
            double spacing = barWidth * 0.5;
            double maxHeight = ActualHeight;

            var foregroundBinding = new Binding("Foreground")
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
                    CornerRadius = new CornerRadius(barWidth / 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = (i == BarCount - 1)
                                ? new Thickness(0)
                                : new Thickness(0, 0, spacing, 0)
                };
                bar.SetBinding(Border.BackgroundProperty, foregroundBinding);

                Bars.Children.Add(bar);

                if (Animate)
                    AnimateBar(bar, maxHeight, i);
            }
        }
        private void AnimateBar(Border bar, double maxHeight, int index)
        {
            double min = maxHeight * 0.30;
            double max = maxHeight;

            double phaseStep = _waveDuration * 0.30;

            var animation = new DoubleAnimation
            {
                From = min,
                To = max,
                Duration = TimeSpan.FromSeconds(_waveDuration),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromSeconds(index * phaseStep),
                EasingFunction = new SineEase
                {
                    EasingMode = EasingMode.EaseInOut
                }
            };

            var storyboard = new Storyboard();

            storyboard.Children.Add(animation);

            Storyboard.SetTarget(animation, bar);
            Storyboard.SetTargetProperty(
                animation,
                new PropertyPath(FrameworkElement.HeightProperty));

            storyboard.Begin(bar, true);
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
                    bar.BeginAnimation(HeightProperty, null);
            }
        }
    }
}
