using MusicWrap.UI.Helpers;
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

namespace MusicWrap.UI.Controls
{
    public partial class ColorPicker : UserControl
    {
        // flags
        private bool IsDragingHue = false;
        private bool IsDragingSL = false;

        private ModalSession? _modalSession;


        public ColorPicker()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        #region Dependency Properties

        public Color? SelectedColor
        {
            get { return (Color?)GetValue(SelectedColorProperty); }
            set { SetValue(SelectedColorProperty, value); }
        }
        public static readonly DependencyProperty SelectedColorProperty =
            DependencyProperty.Register(nameof(SelectedColor), typeof(Color?), typeof(ColorPicker), new PropertyMetadata(null));



        public bool TextEditorOpen
        {
            get { return (bool)GetValue(TextEditorOpenProperty); }
            set { SetValue(TextEditorOpenProperty, value); }
        }
        public static readonly DependencyProperty TextEditorOpenProperty =
            DependencyProperty.Register(nameof(TextEditorOpen), typeof(bool), typeof(ColorPicker), new PropertyMetadata(false));



        #endregion
        #region Events
        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            InitializeHueSlider();
            UpdateSaturationLuminosityPanel();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            // TODO.
        }

        #endregion

        private async void OnSelectorOpen(object sender, RoutedEventArgs e)
        {
            if (_modalSession is not null) return;

            var colorBeforeOpen = SelectedColor;

            try
            {
                var sent = await WindowHelper.ShowOverlayModalAsync(this, session =>
                {
                    _modalSession = session;
                    return PART_EditorContent;
                });

                if (!sent) SelectedColor = colorBeforeOpen;
            }
            finally
            {
                _modalSession = null;
                if (PART_EditorContent.Parent is null)
                    PART_Root.Children.Add(PART_EditorContent);
                PART_Button.Focus();
            }
        }
        #region LifeCyle
        private void OnEditorSubmit(object sender, RoutedEventArgs e) => _modalSession?.Submit();
        private void OnEditorCancel(object sender, RoutedEventArgs e) => _modalSession?.Cancel();

        private void OnHueSliderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed)
                return;

            IsDragingHue = true;
            PART_HueSlider.CaptureMouse();
            SetEventHue(e);
        }
        private void OnHueSliderMouseMove(object sender, MouseEventArgs e)
        {
            if (!IsDragingHue)
                return;
            SetEventHue(e);
        }
        private void OnHueSliderMouseLeave(object sender, MouseEventArgs e)
        {
            if (!IsDragingHue)
                return;
            IsDragingHue = false;
            PART_HueSlider.ReleaseMouseCapture();
        }

        private void OnHueSliderMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!IsDragingHue)
                return;
            IsDragingHue = false;
            PART_HueSlider.ReleaseMouseCapture();
        }

        #endregion
        #region Internal
        private void SetEventHue(MouseEventArgs e)
        {
            var (normalize, _) = GetNormalizeFromMouse(e);
            SelectedColor = ColorHelper.FromHSL(normalize * 360, 1, 0.5);
            UpdateSaturationLuminosityPanel();
            UpdateHueThumbPosition(normalize);
        }

        private (double normalize, Point pos) GetNormalizeFromMouse(MouseEventArgs e)
        {
            Point pos = e.GetPosition(PART_HueSlider);

            double total = PART_HueSlider.ActualWidth;

            if (total <= 0)
                return (0, pos);

            double normalize = pos.X / total;
            normalize = Math.Clamp(normalize, 0, 1);
            return (normalize, pos);

        }
        #endregion
        #region Rendering
        private void InitializeHueSlider()
        {
            PART_HueSlider.Fill = new LinearGradientBrush(
                new GradientStopCollection()
                {
                    new GradientStop(Colors.Red, 0.0),
                    new GradientStop(Colors.Yellow, 1.0 / 6.0),
                    new GradientStop(Colors.Lime, 2.0 / 6.0),
                    new GradientStop(Colors.Cyan, 3.0 / 6.0),
                    new GradientStop(Colors.Blue, 4.0 / 6.0),
                    new GradientStop(Colors.Magenta, 5.0 / 6.0),
                    new GradientStop(Colors.Red, 1.0)
                },
                new Point(0, 0),
                new Point(1, 0));
            PART_HueSlider.MouseDown += OnHueSliderMouseDown;
            PART_HueSlider.MouseMove += OnHueSliderMouseMove;
            PART_HueSlider.MouseUp += OnHueSliderMouseUp;
            PART_HueSlider.MouseLeave += OnHueSliderMouseLeave;
        }
        private void UpdateHueThumbPosition(double normalize)
        {
            double positiony = normalize * PART_HueSlider.ActualWidth;
            PART_HueSliderThumb.Margin = new Thickness(positiony - PART_HueSliderThumb.Width / 2, 0, 0, 0);
        }
        private void UpdateSaturationLuminosityPanel()
        {
            PART_SaturationLuminosity.Fill = new LinearGradientBrush(
                new GradientStopCollection()
                {
                    new GradientStop(Colors.White, 0.0),
                    new GradientStop(SelectedColor ?? Colors.Transparent, 1.0)
                },
                new Point(0, 0),
                new Point(1, 0));
        }
        #endregion
    }
}
