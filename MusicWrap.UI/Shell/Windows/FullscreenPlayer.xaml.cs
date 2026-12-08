using MusicWrap.Data.User.Models;
using MusicWrap.UI.Features.Lyrics.View;
using MusicWrap.UI.Features.Playback.Views;
using MusicWrap.UI.Shaders;
using MusicWrap.UI.Shell.ViewModel;
using MusicWrap.UI.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace MusicWrap.UI.Shell.Windows
{
    /// <summary>
    /// Lógica de interacción para FullScreenWindow.xaml
    /// </summary>
    public partial class FullScreenWindow : UserControl
    {
        private readonly TimeSpan PanelAnimationDuration = TimeSpan.FromMilliseconds(300);
        private readonly LyricsView LyricsView;
        private readonly QueueListPage QueueListPage;
        private readonly Grid _panelHost = new();
        private readonly TranslateTransform _panelSlide = new();
        private UIElement? _openPanelChild;

        // hide mouse cursor after a few seconds of inactivity
        private readonly DispatcherTimer _inactivityTimer;
        private bool _isCursorHidden;
        private int _openSubmenuCount;
        private Window? _hostWindow;


        public FullScreenWindow(FullscreenWindowViewModel viewmodel, QueueListPage queueListPage)
        {
            InitializeComponent();
            PanelContainer.RenderTransform = _panelSlide;

            QueueListPage = queueListPage;
            QueueListPage.Margin = new Thickness(0, 52, 52, 52);
            QueueListPage.ShowToolbar = false;

            LyricsView = new LyricsView
            {
                FontSize = 36,
                LyricsPadding = new Thickness(0, 24, 0, 24),
                AllowScroll = false,
                AllowSeek = false,
                ShowToolbar = false,
                LyricsAligment = TextAlignment.Left,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 52, 52, 0),
                IsHitTestVisible = false
            };

            QueueListPage.Visibility = Visibility.Collapsed;

            _panelHost.Children.Add(LyricsView);
            _panelHost.Children.Add(QueueListPage);
            PanelContainer.Child = _panelHost;

            DataContext = viewmodel;

            SizeChanged += (_, _) => ApplyProgress();


            _inactivityTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _inactivityTimer.Tick += OnInactivityTimerTick;

            PreviewMouseMove += OnPreviewMouseMove;
            MouseLeave += OnMouseLeave;

        }

        #region Dependency Properties
        public double PanelProgress
        {
            get { return (double)GetValue(PanelProgressProperty); }
            set { SetValue(PanelProgressProperty, value); }
        }
        public static readonly DependencyProperty PanelProgressProperty =
            DependencyProperty.Register(nameof(PanelProgress), typeof(double), typeof(FullScreenWindow), new PropertyMetadata(0d, OnPanelProgressChanged));
        private static void OnPanelProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((FullScreenWindow)d).ApplyProgress();


        public double PanelShare
        {
            get { return (double)GetValue(PanelShareProperty); }
            set { SetValue(PanelShareProperty, value); }
        }
        public static readonly DependencyProperty PanelShareProperty =
            DependencyProperty.Register(nameof(PanelShare), typeof(double), typeof(FullScreenWindow), new PropertyMetadata(0.5d, OnLayoutChanged));
        private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((FullScreenWindow)d).ApplyProgress();

        private void OnViewmodelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(FullscreenWindowViewModel.ActivePanel))
            {
                ApplyPanelState(animate: true);
            }
        }

        #endregion

        private void ApplyProgress()
        {
            double w = ActualWidth;
            if (w <= 0) return;

            double panelWidth = w * PanelShare;
            double t = PanelProgress;

            PanelContainer.Width = panelWidth;
            _panelSlide.X = panelWidth * (1 - t);
            ArtworkHost.Width = w - panelWidth * t;
        }

        private void AnimateValue(DependencyProperty dp, double target, bool closing, EventHandler? completed = null)
        {
            var anim = new DoubleAnimation
            {
                From = (double)GetValue(dp),
                To = target,
                Duration = PanelAnimationDuration,
                EasingFunction = new QuadraticEase
                {
                    EasingMode = closing ? EasingMode.EaseIn : EasingMode.EaseOut
                },
                FillBehavior = FillBehavior.HoldEnd
            };
            if (completed is not null) anim.Completed += completed;
            BeginAnimation(dp, anim);
        }

        private void SnapValue(DependencyProperty dp, double value)
        {
            BeginAnimation(dp, null);
            SetValue(dp, value);
        }

        private void ApplyPanelState(bool animate)
        {
            if (DataContext is not FullscreenWindowViewModel vm) return;

            bool shouldShow = ShouldShowPanel(vm);
            bool isOpen = _openPanelChild is not null;
            double targetShare = ShareFor(vm);

            if (shouldShow)
            {
                UIElement target = ResolvePanelChild(vm);
                if (isOpen)
                {
                    bool switchChild = !ReferenceEquals(_openPanelChild, target);
                    if (switchChild)
                    {
                        ShowPanelChild(target);
                        _openPanelChild = target;
                    }
                    if (Math.Abs(PanelShare - targetShare) > 0.0001)
                    {
                        if (animate) AnimateValue(PanelShareProperty, targetShare, closing: false);
                        else SnapValue(PanelShareProperty, targetShare);
                    }
                    return;
                }

                ShowPanelChild(target);
                _openPanelChild = target;

                SnapValue(PanelShareProperty, targetShare);

                if (animate) AnimateValue(PanelProgressProperty, 1d, closing: false);
                else SnapValue(PanelProgressProperty, 1d);
            }
            else
            {
                if (!isOpen)
                {
                    if (!animate) SnapValue(PanelProgressProperty, 0d);
                    return;
                }

                _openPanelChild = null;

                if (animate)
                {
                    AnimateValue(PanelProgressProperty, 0d, closing: true, completed: (_, _) =>
                    {
                        if (_openPanelChild is not null) return;
                        if (DataContext is FullscreenWindowViewModel v && ShouldShowPanel(v)) return;

                        SnapValue(PanelProgressProperty, 0d);
                        HidePanelChildren();
                    });
                }
                else
                {
                    SnapValue(PanelProgressProperty, 0d);
                    HidePanelChildren();
                }

            }

        }

        private void HidePanelChildren()
        {
            LyricsView.Visibility = Visibility.Collapsed;
            QueueListPage.Visibility = Visibility.Collapsed;
        }

        private void ShowPanelChild(UIElement target)
        {
            LyricsView.Visibility = ReferenceEquals(target, LyricsView) ? Visibility.Visible : Visibility.Collapsed;
            QueueListPage.Visibility = ReferenceEquals(target, QueueListPage) ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool ShouldShowPanel(FullscreenWindowViewModel vm) => vm.ActivePanel switch
        {
            FullscreenPlayerPanel.Lyrics => LyricsView.HasLyrics && LyricsView.HasSyncedLyrics,
            FullscreenPlayerPanel.Queue => true,
            _ => false
        };

        private UIElement ResolvePanelChild(FullscreenWindowViewModel vm) => vm.ActivePanel switch
        {
            FullscreenPlayerPanel.Queue => QueueListPage,
            _ => LyricsView,
        };


        private static double ShareFor(FullscreenWindowViewModel vm) => vm.ActivePanel switch
        {
            FullscreenPlayerPanel.Queue => 0.3,
            FullscreenPlayerPanel.Lyrics => 0.5,
            _ => 0.5,
        };

        private void RootFullScreenWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is FullscreenWindowViewModel vm)
            {
                vm.PlayerViewModel.PropertyChanged -= OnPlayerViewModelPropertyChanged;
                vm.PlayerViewModel.PropertyChanged += OnPlayerViewModelPropertyChanged;
                vm.PropertyChanged -= OnViewmodelPropertyChanged;
                vm.PropertyChanged += OnViewmodelPropertyChanged;
            }

            LyricsView.LyricsStateChanged -= LyricsControl_LyricsStateChanged;
            LyricsView.LyricsStateChanged += LyricsControl_LyricsStateChanged;

            ApplyPanelState(animate: false);
            ApplyProgress();
            ScaleUIElements();

            RemoveHandler(MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(OnAnySubmenuOpened));
            AddHandler(MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(OnAnySubmenuOpened));
            RemoveHandler(MenuItem.SubmenuClosedEvent, new RoutedEventHandler(OnAnySubmenuClosed));
            AddHandler(MenuItem.SubmenuClosedEvent, new RoutedEventHandler(OnAnySubmenuClosed));

            _hostWindow = Window.GetWindow(this);
            if (_hostWindow is not null)
            {
                _hostWindow.Activated -= OnHostWindowActivated;
                _hostWindow.Activated += OnHostWindowActivated;
                _hostWindow.Deactivated -= OnHostWindowDeactivated;
                _hostWindow.Deactivated += OnHostWindowDeactivated;
            }
        }
        private void RootFullScreenWindow_Unloaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is FullscreenWindowViewModel vm)
            {
                vm.PlayerViewModel.PropertyChanged -= OnPlayerViewModelPropertyChanged;
                vm.PropertyChanged -= OnViewmodelPropertyChanged;
            }
            
            _inactivityTimer.Stop();
            _inactivityTimer.Tick -= OnInactivityTimerTick;
            PreviewMouseMove -= OnPreviewMouseMove;
            MouseLeave -= OnMouseLeave;

            LyricsView.LyricsStateChanged -= LyricsControl_LyricsStateChanged;

            RemoveHandler(MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(OnAnySubmenuOpened));
            RemoveHandler(MenuItem.SubmenuClosedEvent, new RoutedEventHandler(OnAnySubmenuClosed));

            if (_hostWindow is not null)
            {
                _hostWindow.Activated -= OnHostWindowActivated;
                _hostWindow.Deactivated -= OnHostWindowDeactivated;
                _hostWindow = null;
            }

            Mouse.OverrideCursor = null;
        }
        private void OnPlayerViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(PlayerViewModel.CurrentTrackImagePath)) return;
            if (DataContext is not FullscreenWindowViewModel vm) return;
            if (string.IsNullOrEmpty(vm.PlayerViewModel.CurrentTrackImagePath)) return;
        }

        private void ScaleUIElements()
        {
            var dpi = VisualTreeHelper.GetDpi(this);

            ArtworkBorder.Height = 640 / dpi.DpiScaleY;
            ArtworkBorder.Width = 640 / dpi.DpiScaleX;

            SpectrumVisualizer.Height = 100 / dpi.DpiScaleY;
        }

        private void LyricsControl_LyricsStateChanged(object? sender, LyricsStateChangedEventArgs e) => ApplyPanelState(animate: true);

        private void VolumeButton_Click(object sender, RoutedEventArgs e)
        {
            VolumePopup.IsOpen = true;
        }

        private int _shaderRevealVersion;

        private void BackgropRoot_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not FrameworkElement backdrop) return;

            int version = ++_shaderRevealVersion;

            if (backdrop.Visibility != Visibility.Visible)
            {
                FluidShader.StopAnimation();
                AmbientBackdrop.Visibility = Visibility.Collapsed;
                return;
            }
            Dispatcher.InvokeAsync(() =>
           {
               if (version != _shaderRevealVersion) return;
               if (!backdrop.IsVisible) return;

               AmbientBackdrop.Visibility = Visibility.Visible;
               FluidShader.StartAnimation();
           }, DispatcherPriority.ContextIdle);
        }

        private void OnMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_isCursorHidden)
            {
                ApplyActivityState();
            }
        }

        private void OnPreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_isCursorHidden)
            {
                ApplyActivityState();
            }

            _inactivityTimer.Stop();
            _inactivityTimer.Start();
        }

        private void OnInactivityTimerTick(object? sender, EventArgs e)
        {
            _inactivityTimer.Stop();

            if (_openSubmenuCount > 0) return;
            if (_hostWindow is { IsActive: false }) return;

            if (!_isCursorHidden) ApplyInactivityState();
        }

        private void ApplyInactivityState()
        {
            Mouse.OverrideCursor = Cursors.None;
            AnimateOpacityOfElement(WindowTopbar, 0d, fadeIn: false);
            AnimateOpacityOfElement(PLaybackControlContainer, 0d, fadeIn: false);
            AnimateOpacityOfElement(CurrentPositionTextblock, 0d, fadeIn: false);
            AnimateOpacityOfElement(TotalDurationTextblock, 0d, fadeIn: false);

            _isCursorHidden = true;
        }
        private void ApplyActivityState()
        {
            Mouse.OverrideCursor = null;
            AnimateOpacityOfElement(WindowTopbar, 1d, fadeIn: true);
            AnimateOpacityOfElement(PLaybackControlContainer, 1d, fadeIn: true);
            AnimateOpacityOfElement(CurrentPositionTextblock, 1d, fadeIn: true);
            AnimateOpacityOfElement(TotalDurationTextblock, 1d, fadeIn: true);


            _isCursorHidden = false;
        }

        private void AnimateOpacityOfElement(UIElement element, double targetOpacity, bool fadeIn)
        {
            var anim = new DoubleAnimation
            {
                From = element.Opacity,
                To = targetOpacity,
                Duration = PanelAnimationDuration,
                EasingFunction = new QuadraticEase
                {
                    EasingMode = fadeIn ? EasingMode.EaseOut : EasingMode.EaseIn
                },
                FillBehavior = FillBehavior.HoldEnd
            };
            element.BeginAnimation(UIElement.OpacityProperty, anim);
        }

        private void OnAnySubmenuOpened(object sender, RoutedEventArgs e)
        {
            _openSubmenuCount++;
            _inactivityTimer.Stop();

            if (_isCursorHidden) ApplyActivityState();
        }

        private void OnAnySubmenuClosed(object sender, RoutedEventArgs e)
        {
            if (_openSubmenuCount > 0) _openSubmenuCount--;
            if (_openSubmenuCount > 0) return;

            _inactivityTimer.Stop();
            _inactivityTimer.Start();
        }

        private void OnHostWindowActivated(object? sender, EventArgs e)
        {
            if (_isCursorHidden) ApplyActivityState();

            _inactivityTimer.Stop();
            _inactivityTimer.Start();
        }

        private void OnHostWindowDeactivated(object? sender, EventArgs e)
        {
            _inactivityTimer.Stop();
            if (_isCursorHidden) ApplyActivityState();
        }
    }
}
