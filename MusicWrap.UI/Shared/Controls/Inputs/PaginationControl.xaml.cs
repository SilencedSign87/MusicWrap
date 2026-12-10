using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MusicWrap.UI.Controls
{
    /// <summary>
    /// Lógica de interacción para PaginationControl.xaml
    /// </summary>
    public partial class PaginationControl : UserControl
    {
        #region Dependecy Properties

        public event EventHandler<int>? PageChanged;

        public int CurrentPageIndex
        {
            get { return (int)GetValue(CurrentPageIndexProperty); }
            set { SetValue(CurrentPageIndexProperty, value); }
        }

        public static readonly DependencyProperty CurrentPageIndexProperty =
            DependencyProperty.Register(nameof(CurrentPageIndex), typeof(int), typeof(PaginationControl),
                new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnCurrentPageIndexChanged));

        private static void OnCurrentPageIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PaginationControl control)
            {
                control.OnCurrentPageIndexChanged((int)e.NewValue);
            }
        }

        protected virtual void OnCurrentPageIndexChanged(int newValue)
        {
            UpdateButtonStates();
            PageChanged?.Invoke(this, newValue);
        }

        public int TotalPages
        {
            get { return (int)GetValue(TotalPagesProperty); }
            set { SetValue(TotalPagesProperty, value); }
        }

        public static readonly DependencyProperty TotalPagesProperty =
            DependencyProperty.Register(nameof(TotalPages), typeof(int), typeof(PaginationControl), new FrameworkPropertyMetadata(1, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnTotalPagesChanged));

        private static void OnTotalPagesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PaginationControl control)
                control.UpdateButtonStates();
        }

        public Orientation Orientation
        {
            get { return (Orientation)GetValue(OrientationProperty); }
            set { SetValue(OrientationProperty, value); }
        }

        public static readonly DependencyProperty OrientationProperty =
            DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(PaginationControl),
                new FrameworkPropertyMetadata(
                    Orientation.Horizontal,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                    OnOrientationChanged
                    ));

        public int ButtonSeparation
        {
            get { return (int)GetValue(ButtonSeparationProperty); }
            set { SetValue(ButtonSeparationProperty, value); }
        }
        public static readonly DependencyProperty ButtonSeparationProperty =
            DependencyProperty.Register(nameof(ButtonSeparation), typeof(int), typeof(PaginationControl),
                new FrameworkPropertyMetadata(
                    12,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                    OnSeparationChanged
                ));

        #endregion

        public PaginationControl()
        {
            InitializeComponent();

            UpdateButtonLayout();
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            if (CurrentPageIndex <= 0)
            {
                PreviousButton.IsEnabled = false;
            }
            else
            {
                PreviousButton.IsEnabled = true;
            }

            if (CurrentPageIndex >= TotalPages - 1)
            {
                NextButton.IsEnabled = false;
            }
            else
            {
                NextButton.IsEnabled = true;
            }
        }

        #region Events
        private void NextButton_Click(object sender, RoutedEventArgs e)
        {
            var targetPage = Math.Min(CurrentPageIndex + 1, TotalPages - 1);
            if (targetPage != CurrentPageIndex)
            {
                CurrentPageIndex = targetPage;
            }
        }
        private void NextButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            AnimateIcon(ChevronRightIconTransform, 4, Orientation == Orientation.Horizontal);
        }
        private void NextButton_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            AnimateIcon(ChevronRightIconTransform, 0, Orientation == Orientation.Horizontal);
        }
        private void PreviousButton_Click(object sender, RoutedEventArgs e)
        {
            var targetPage = Math.Max(CurrentPageIndex - 1, 0);
            if (targetPage != CurrentPageIndex)
            {
                CurrentPageIndex = targetPage;
            }
        }
        private void PreviousButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            AnimateIcon(ChevronLeftIconTransform, -4, Orientation == Orientation.Horizontal);
        }
        private void PreviousButton_PreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            AnimateIcon(ChevronLeftIconTransform, 0, Orientation == Orientation.Horizontal);
        }
        #endregion
        #region Rendering
        private void UpdateButtonLayout()
        {
            if (PaginationGrid is null) return;

            PaginationGrid.ColumnDefinitions.Clear();
            PaginationGrid.RowDefinitions.Clear();

            if (Orientation == Orientation.Horizontal)
            {
                PaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                PaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ButtonSeparation) });
                PaginationGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                MoveToGridPosition(PreviousButton, 0, 0);
                MoveToGridPosition(NextButton, 0, 2);
            }
            else
            {
                PaginationGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                PaginationGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ButtonSeparation) });
                PaginationGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                MoveToGridPosition(PreviousButton, 0, 0);
                MoveToGridPosition(NextButton, 2, 0);
            }
        }
        private void AnimateIcon(TranslateTransform transform, double offset, bool horizontal = true)
        {
            var animation = new DoubleAnimation
            {
                To = offset,
                Duration = TimeSpan.FromMilliseconds(120),
                EasingFunction = new CubicEase
                {
                    EasingMode = EasingMode.EaseOut
                }
            };

            transform.BeginAnimation(horizontal ? TranslateTransform.XProperty : TranslateTransform.YProperty, animation);
        }

        #endregion
        #region Callbacks
        private static void OnSeparationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PaginationControl control)
                control.UpdateButtonLayout();
        }
        private static void OnOrientationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PaginationControl control)
                control.UpdateButtonLayout();
        }

        private static void MoveToGridPosition(UIElement element, int row, int column)
        {
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
        }
        #endregion
    }
}
