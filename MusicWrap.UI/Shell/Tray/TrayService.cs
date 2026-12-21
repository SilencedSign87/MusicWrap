using Hardcodet.Wpf.TaskbarNotification;
using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Threading;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.Shell.Tray;
using MusicWrap.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Services
{
    public class TrayService : IStartupInitializer, IDisposable
    {
        private readonly IServiceProvider _serviceProvider;
        private TaskbarIcon? _trayIcon;
        private TrayFlyoutWindow? _flyout;
        private bool _isSubscribed;

        public TrayService(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public void Initialize()
        {
            var viewModel = _serviceProvider.GetRequiredService<TaskbarIconViewModel>();
            _trayIcon ??= CreateTrayIcon(viewModel);
            _trayIcon.Visibility = Visibility.Visible;

            if (!_isSubscribed)
            {
                _trayIcon.TrayLeftMouseUp += _trayIcon_TrayLeftMouseUp;
                _isSubscribed = true;
            }

        }

        private void _trayIcon_TrayLeftMouseUp(object sender, RoutedEventArgs e)
        {
            ToggleFlyout();
        }

        public void ShowFlyout()
        {
            if (_flyout is null || !_flyout.IsLoaded)
                _flyout = _serviceProvider.GetRequiredService<TrayFlyoutWindow>();

            _flyout.ShowFlyout();
        }
        public void HideFlyout()
        {
            _flyout?.AnimateClose();
        }
        public void ToggleFlyout()
        {
            if (_flyout == null || !_flyout.IsVisible)
                ShowFlyout();
            else
                HideFlyout();
        }

        #region Internal 
        private TaskbarIcon CreateTrayIcon(TaskbarIconViewModel viewModel)
        {
            var playPauseIcon = new TextBlock { FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons") };
            XAMLHelper.SetBinding(playPauseIcon, TextBlock.TextProperty,
                                  nameof(TaskbarIconViewModel.PlayPauseIcon), viewModel);

            var playPauseItem = new MenuItem { Icon = playPauseIcon };
            XAMLHelper.SetBinding(playPauseItem, MenuItem.HeaderProperty,
                                  nameof(TaskbarIconViewModel.PlayPauseStatus), viewModel);
            XAMLHelper.SetBinding(playPauseItem, MenuItem.CommandProperty,
                                  nameof(TaskbarIconViewModel.TogglePlayPauseCommand), viewModel);

            var menu = new ContextMenu();
            menu.Items.Add(playPauseItem);
            menu.Items.Add(CreateMenuItem("Stop", "E71A", nameof(TaskbarIconViewModel.StopCommand), viewModel));
            menu.Items.Add(CreateMenuItem("Next", "E893", nameof(TaskbarIconViewModel.NextCommand), viewModel));
            menu.Items.Add(CreateMenuItem("Previous", "E892", nameof(TaskbarIconViewModel.PreviousCommand), viewModel));
            menu.Items.Add(CreateMenuItem("Shuffle", "E8B1", nameof(TaskbarIconViewModel.ShuffleCommand), viewModel));
            menu.Items.Add(CreateMenuItem("More information", "E946", nameof(TaskbarIconViewModel.InfoCommand), viewModel));
            menu.Items.Add(new Separator());
            menu.Items.Add(CreateMenuItem("Open MusicWrap", "E8A7", nameof(TaskbarIconViewModel.OpenMainWindowCommand), viewModel));
            menu.Items.Add(CreateMenuItem("Exit MusicWrap", "E711", nameof(TaskbarIconViewModel.ExitAppCommand), viewModel));

            return new TaskbarIcon
            {
                IconSource = XAMLHelper.CreateImageFromResources("icon.ico"),
                ToolTipText = "MusicWrap",
                ContextMenu = menu
            };
        }
        private static MenuItem CreateMenuItem(string header, string glyph, string commandPath, TaskbarIconViewModel viewModel)
        {
            var item = new MenuItem
            {
                Header = header,
                Icon = XAMLHelper.CreateGlyphIcon(glyph)
            };
            XAMLHelper.SetBinding(item, MenuItem.CommandProperty, commandPath, viewModel);
            return item;
        }

        public void Dispose()
        {
            if (_flyout is not null)
            {
                _flyout.Close();
                _flyout = null;
            }

            if (_trayIcon is not null)
            {
                if (_isSubscribed)
                {
                    _trayIcon.TrayLeftMouseUp -= _trayIcon_TrayLeftMouseUp;
                    _isSubscribed = false;
                }

                _trayIcon.Visibility = Visibility.Collapsed;
                _trayIcon.DataContext = null;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }
        #endregion
    }
}




