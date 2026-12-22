using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MusicWrap.UI.Controls
{
    public partial class ProgressRing : UserControl
    {
        private const double Radius = 40;

        private Storyboard? _indeterminateStoryboard;
        public ProgressRing()
        {
            InitializeComponent();

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            UpdateVisualState();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopIndeterminateAnimation();
        }


        #region Dependency Properties

        public double StrokeThickness
        {
            get { return (double)GetValue(StrokeThicknessProperty); }
            set { SetValue(StrokeThicknessProperty, value); }
        }
        public static readonly DependencyProperty StrokeThicknessProperty =
            DependencyProperty.Register(nameof(StrokeThickness), typeof(double), typeof(ProgressRing), new FrameworkPropertyMetadata(8d, FrameworkPropertyMetadataOptions.AffectsRender));


        public double Progress
        {
            get { return (double)GetValue(ProgressProperty); }
            set { SetValue(ProgressProperty, value); }
        }
        public static readonly DependencyProperty ProgressProperty =
            DependencyProperty.Register(nameof(Progress), typeof(double), typeof(ProgressRing), 
                new PropertyMetadata(0d, OnProgressChanged),
                value=> value is double d &&
                         !double.IsNaN(d) &&
                         !double.IsInfinity(d) &&
                         d >= 0 && d <= 100);

        private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ProgressRing progressRing)
            {
                progressRing.UpdateVisualState();
            }
        }

        public bool IsIndeterminate
        {
            get { return (bool)GetValue(IsIndeterminateProperty); }
            set { SetValue(IsIndeterminateProperty, value); }
        }
        public static readonly DependencyProperty IsIndeterminateProperty =
            DependencyProperty.Register(nameof(IsIndeterminate), typeof(bool), typeof(ProgressRing), new PropertyMetadata(false));


        private double IndeterminateProgress
        {
            get { return (double)GetValue(IndeterminateProgressProperty); }
            set { SetValue(IndeterminateProgressProperty, value); }
        }
        private static readonly DependencyProperty IndeterminateProgressProperty =
            DependencyProperty.Register(
                nameof(IndeterminateProgress),
                typeof(double),
                typeof(ProgressRing),
                new PropertyMetadata(0d, OnIndeterminateProgressChanged));

        private static void OnIndeterminateProgressChanged(
            DependencyObject d,
            DependencyPropertyChangedEventArgs e)
        {
            if (d is ProgressRing ring && ring.IsIndeterminate)
            {
                ring.SetArc((double)e.NewValue / 100d * 360d);
            }
        }
        #endregion

        #region Internal
        private void UpdateProgress()
        {
            if (IsIndeterminate)
                return;

            SetArc(Progress / 100d * 360d);
        }

        private void UpdateVisualState()
        {
            if (!IsLoaded)
                return;

            if (IsIndeterminate)
                StartIndeterminateAnimation();
            else
            {
                StopIndeterminateAnimation();
                UpdateProgress();
            }
        }

        private void StartIndeterminateAnimation()
        {
            if (_indeterminateStoryboard != null)
                return;

            SetArc(0d);

            var rotationAnimation = new DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = TimeSpan.FromSeconds(1.2),
                RepeatBehavior = RepeatBehavior.Forever
            };

            Storyboard.SetTarget(rotationAnimation, PART_Progress);
            Storyboard.SetTargetProperty(
                rotationAnimation,
                new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));

            var sweepAnimation = new DoubleAnimation
            {
                From = 0,
                To = 70,
                Duration = TimeSpan.FromSeconds(1.2),
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            Storyboard.SetTarget(sweepAnimation, this);
            Storyboard.SetTargetProperty(
                sweepAnimation,
                new PropertyPath(IndeterminateProgressProperty));

            _indeterminateStoryboard = new Storyboard();
            _indeterminateStoryboard.Children.Add(rotationAnimation);
            _indeterminateStoryboard.Children.Add(sweepAnimation);

            _indeterminateStoryboard.Begin(
                this,
                HandoffBehavior.SnapshotAndReplace,
                true);
        }

        private void StopIndeterminateAnimation()
        {
            _indeterminateStoryboard?.Stop(this);
            _indeterminateStoryboard = null;
        }

        private void SetArc(double angle)
        {
            if (angle <= 0)
            {
                ProgressFigure.Segments.Clear();
                return;
            }

            if (angle >= 360)
                angle = 359.999;

            double radians = angle * Math.PI / 180d;

            var endPoint = new Point(
                50 + Radius * Math.Sin(radians),
                50 - Radius * Math.Cos(radians));

            ProgressFigure.StartPoint = new Point(50, 10);
            ProgressFigure.Segments.Clear();
            ProgressFigure.Segments.Add(new ArcSegment
            {
                Point = endPoint,
                Size = new Size(Radius, Radius),
                IsLargeArc = angle > 180,
                SweepDirection = SweepDirection.Clockwise
            });
        }

        #endregion
    }
}
