using MusicWrap.Core.Services.Playback;
using MusicWrap.Data.User.Models;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.Services;
using MusicWrap.UI.Shared.Services;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace MusicWrap.UI.Shell.Windows
{
    /// <summary>
    /// Lógica de interacción para ShellWindow.xaml
    /// </summary>
    public partial class ShellWindow : Window
    {
        private readonly WindowChrome mainPlayerChrome = new()
        {
            CaptionHeight = 32,
            CornerRadius = new CornerRadius(12),
            GlassFrameThickness = new Thickness(-1),
            ResizeBorderThickness = new Thickness(4),
            UseAeroCaptionButtons = true,
            NonClientFrameEdges = NonClientFrameEdges.None
        };
        private readonly WindowChrome compactPlayerChrome = new()
        {
            CaptionHeight = 250,
            CornerRadius = new CornerRadius(12),
            GlassFrameThickness = new Thickness(1),
            ResizeBorderThickness = new Thickness(4),
            UseAeroCaptionButtons = true,
            NonClientFrameEdges = NonClientFrameEdges.None
        };
        private bool _isInitializing = true;
        private readonly WindowManagerService _windowManager;
        private readonly MusicWrapSettings _settings;
        private readonly MusicPlayerService _musicPlayerService;
        private readonly TrackActionService _trackActionService;
        public PlayerMode CurrentMode { get; private set; }
        public ShellWindow(WindowManagerService windowManager, MusicWrapSettings settings, MusicPlayerService musicPlayerService, TrackActionService trackActionService)
        {
            InitializeComponent();
            _windowManager = windowManager;
            _settings = settings;
            _musicPlayerService = musicPlayerService;
            _trackActionService = trackActionService;
            CurrentMode = PlayerMode.MainPlayer;
        }
        public void ApplyMode(PlayerMode mode)
        {
            CaptureCurrentModeBounds();

            bool modeChanging = mode != CurrentMode;
            if (modeChanging)
            {
                ContentHost.Visibility = Visibility.Hidden;
            }

            CurrentMode = mode;

            switch (CurrentMode)
            {
                case PlayerMode.MainPlayer:
                    ConfigureMainPlayer();
                    if (!RestoreStateBounds(_settings.MainPlayerBounds, true))
                        WindowState = WindowState.Normal;
                    break;
                case PlayerMode.CompactPlayer:
                    ConfigureCompactPlayer();
                    RestoreStateBounds(_settings.CompactPlayerBounds, false);
                    break;
                case PlayerMode.FullScreenPlayer:
                    ConfigureFullScreenPlayer();
                    break;
            }
            if (_isInitializing) _isInitializing = false;

            if (modeChanging)
                Dispatcher.InvokeAsync(
                    () => ContentHost.Visibility = Visibility.Visible,
                    System.Windows.Threading.DispatcherPriority.Loaded
                );

        }
        public void SetContent(UIElement content)
        {
            ContentHost.Content = content;
        }

        #region PlayerModes
        private void ConfigureMainPlayer()
        {
            WindowStyle = WindowStyle.SingleBorderWindow;

            WindowChrome.SetWindowChrome(this, mainPlayerChrome);

            ResizeMode = ResizeMode.CanResize;
            Topmost = false;

            MinWidth = 900;
            MinHeight = 670;
            MaxWidth = double.PositiveInfinity;
            MaxHeight = double.PositiveInfinity;

            Width = 1200;
            Height = 800;

            UpdateContentLayout();
            UpdateLayout();
        }

        private void ConfigureCompactPlayer()
        {
            WindowStyle = WindowStyle.SingleBorderWindow;

            ResizeMode = ResizeMode.CanMinimize;
            Topmost = false;

            MinWidth = 0;
            MinHeight = 0;
            MaxWidth = double.PositiveInfinity;
            MaxHeight = double.PositiveInfinity;

            Width = 250;
            Height = 320;

            WindowChrome.SetWindowChrome(this, compactPlayerChrome);

            ContentHost.Margin = new Thickness(0);

            UpdateLayout();
        }

        private void ConfigureFullScreenPlayer()
        {
            if (WindowState == WindowState.Maximized)
                WindowState = WindowState.Normal;

            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Manual;
            Topmost = false;

            WindowChrome.SetWindowChrome(this, null);
            WindowStyle = WindowStyle.None;

            MinWidth = 0;
            MinHeight = 0;
            MaxWidth = double.PositiveInfinity;
            MaxHeight = double.PositiveInfinity;

            ContentHost.Margin = new Thickness(0);

            UpdateLayout();

            WindowState = WindowState.Maximized;
        }
        private void CaptureCurrentModeBounds()
        {
            if (_isInitializing || CurrentMode == PlayerMode.FullScreenPlayer) return;

            var target = CurrentMode == PlayerMode.MainPlayer
                ? _settings.MainPlayerBounds
                : _settings.CompactPlayerBounds;

            var bounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, Width, Height)
                : RestoreBounds;

            if (bounds.Width <= 0 || bounds.Height <= 0) return;

            target.Left = bounds.Left;
            target.Top = bounds.Top;
            target.Width = bounds.Width;
            target.Height = bounds.Height;
            target.IsMaximized = CurrentMode == PlayerMode.MainPlayer && WindowState == WindowState.Maximized;
        }
        private bool RestoreStateBounds(WindowBoundsState state, bool allowMaximize)
        {
            if (double.IsNaN(state.Left) || double.IsNaN(state.Top) ||
                double.IsNaN(state.Width) || double.IsNaN(state.Height))
                return false;

            Left = state.Left;
            Top = state.Top;
            if (CurrentMode == PlayerMode.MainPlayer)
            {
                Width = state.Width;
                Height = state.Height;
            }

            WindowState = allowMaximize && state.IsMaximized
                ? WindowState.Maximized
                : WindowState.Normal;
            return true;
        }
        #endregion

        #region Listeners
        private void ShellWindow_KeyDown(object sender, KeyEventArgs e)
        {
            Key actualKey = (e.Key == Key.System) ? e.SystemKey : e.Key;
            var modifiers = Keyboard.Modifiers;

            switch (actualKey)
            {
                case Key.F11:
                    Mouse.OverrideCursor = null; // ensure cursor is visible if we are in the middle of a transition

                    if (CurrentMode != PlayerMode.FullScreenPlayer)
                        _windowManager.SwitchToFullScreenPlayer();
                    else
                        _windowManager.SwitchToMainPlayer();

                    e.Handled = true;
                    return;
                case Key.K:
                    if (!WindowHelper.IsTextInputFocused())
                    {
                        if (modifiers.HasFlag(ModifierKeys.Control))
                        {
                            _trackActionService.ShowTrackInformationDialog([_musicPlayerService.CurrentTrackId]);
                            e.Handled = true;
                        }
                        else
                        {
                            _musicPlayerService.TogglePlayPause();
                            e.Handled = true;
                        }
                    }
                    break;
                case Key.L:
                    if (!WindowHelper.IsTextInputFocused())
                    {
                        _musicPlayerService.Next();
                        e.Handled = true;
                    }
                    break;
                case Key.J:
                    if (!WindowHelper.IsTextInputFocused())
                    {
                        _musicPlayerService.Previous();
                        e.Handled = true;
                    }
                    break;
                case Key.OemComma:
                    if (!WindowHelper.IsTextInputFocused())
                    {
                        _windowManager.LaunchSettingsWindow();
                        e.Handled = true;
                    }
                    break;
                case Key.S:
                    if (!WindowHelper.IsTextInputFocused() && modifiers.HasFlag(ModifierKeys.Control))
                    {
                        _settings.IsSidebarOpen = !_settings.IsSidebarOpen;
                        e.Handled = true;
                    }
                    break;
                case Key.I:
                    if (!WindowHelper.IsTextInputFocused() && modifiers.HasFlag(ModifierKeys.Control))
                    {
                        if (CurrentMode != PlayerMode.CompactPlayer)
                            _windowManager.SwitchToCompactPlayer();
                        else
                            _windowManager.SwitchToMainPlayer();
                        e.Handled = true;
                    }
                    break;
            }
        }

        private void ShellWindow_Closing(object? sender, CancelEventArgs e)
        {
            CaptureCurrentModeBounds();

            if (_windowManager.IsShuttingDown)
                return;

            if (_windowManager.ShouldKeepAppInTray())
                return;

            _windowManager.RequestShutdown();
        }

        private void RootShellWindow_StateChanged(object sender, EventArgs e)
        {
            UpdateContentLayout();
        }
        private void UpdateContentLayout()
        {
            ContentHost.Margin = CurrentMode == PlayerMode.MainPlayer &&
                                 WindowState == WindowState.Maximized
                ? new Thickness(8)
                : new Thickness(0);
        }
        private void ShellWindow_Closed(object? sender, EventArgs e)
        {
            Closing -= ShellWindow_Closing;
            Closed -= ShellWindow_Closed;
            KeyDown -= ShellWindow_KeyDown;
        }
        #endregion

    }
}
