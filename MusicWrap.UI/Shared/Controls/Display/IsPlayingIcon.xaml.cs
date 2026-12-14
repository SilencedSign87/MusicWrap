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
    public partial class IsPlayingIcon : UserControl
    {
        private readonly Random _random = new();

        #region Dependency Properties

        public int BarCount
        {
            get { return (int)GetValue(BarCountProperty); }
            set { SetValue(BarCountProperty, value); }
        }

        public static readonly DependencyProperty BarCountProperty =
            DependencyProperty.Register(nameof(BarCount), typeof(int), typeof(IsPlayingIcon),
                new FrameworkPropertyMetadata(5, FrameworkPropertyMetadataOptions.AffectsRender, OnBarCountChanged));

        #endregion

        public IsPlayingIcon()
        {
            InitializeComponent();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        private static void OnBarCountChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is IsPlayingIcon icon && icon.IsLoaded)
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

            double barWidth = ActualWidth / (BarCount * 2);
            double spacing = barWidth * 0.5;
            double maxHeight = ActualHeight;

            for (int i = 0; i < BarCount; i++)
            {
                var bar = new Border
                {
                    Width = barWidth,
                    Height = maxHeight * 0.3,
                    Background = Foreground,
                    CornerRadius = new CornerRadius(barWidth / 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(spacing / 2, 0, spacing / 2, 0)
                };

                Bars.Children.Add(bar);

                AnimateBar(bar, maxHeight);
            }
        }
        private void AnimateBar(Border bar, double maxHeight)
        {
            double min = maxHeight * RandomBetween(0.10, 0.25);
            double max = maxHeight * RandomBetween(0.55, 1.0);

            double duration = RandomBetween(0.35, 0.65);
            double offset = RandomBetween(0.0, 0.5);

            var animation = new DoubleAnimation
            {
                From = min,
                To = max,
                Duration = TimeSpan.FromSeconds(duration),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromSeconds(offset)
            };

            animation.EasingFunction = new SineEase
            {
                EasingMode = EasingMode.EaseInOut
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
