using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using MusicWrap.Data.User.Models;
using MusicWrap.UI.Controls;
using MusicWrap.UI.Features.Lyrics.View;
using MusicWrap.UI.Features.Playback.ViewModels;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.ViewModels;

namespace MusicWrap.UI.Features.Playback.Views
{
    /// <summary>
    /// Lógica de interacción para NowPlayingPage.xaml
    /// </summary>
    public partial class NowPlayingPage : UserControl
    {
        private const double MinInfoWidth = 350;
        private const double MinInfoHeight = 350;
        private const double DefaultAspectRatio = 1.0;

        private double _artworkAspectRatio = DefaultAspectRatio;

        private readonly MusicWrapSettings _userSettings;

        private SpectrumVisualizerControl? _visualizerControl;
        private Binding? _visualizerForegroundBinding;
        private LyricsLineView? _lyricsControl;
        private Binding? _lyricsForegroundBinding;

        public NowPlayingPage(PlayerViewModel viewModel, NowPlayingViewModel helperVm, MusicWrapSettings usersettings)
        {
            DataContext = viewModel;
            _userSettings = usersettings;

            InitializeComponent();

            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _userSettings.PropertyChanged += OnSettingsChanged;

            UpdateViewLayout();
            RenderVisualizer();
        }

        private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(MusicWrapSettings.IsSidebarOpen):
                    RenderVisualizer();
                    break;

            }
        }

        private void RenderVisualizer()
        {
            // visualizer
            if (_userSettings.NowPlaying.PreferredVisualizer == PreferredVisualizer.None
                || _userSettings.IsSidebarOpen)
            {
                VisualizerPresenter.Content = null;
                VisualizerPresenter.Visibility = Visibility.Collapsed;
            }
            else
            {
                VisualizerPresenter.Visibility = Visibility.Visible;
                _visualizerControl ??= new SpectrumVisualizerControl();
                _visualizerControl.BarCount = 128;
                _visualizerControl.SpectrumType = _userSettings.NowPlaying.SpectrumType;
                _visualizerControl.Visualizer = _userSettings.NowPlaying.PreferredVisualizer;
                _visualizerForegroundBinding ??= XAMLHelper.CreateBinding(
                    nameof(Foreground),
                    this,
                    mode: BindingMode.OneWay);

                _visualizerControl.SetBinding(SpectrumVisualizerControl.ForegroundProperty, _visualizerForegroundBinding);

                VisualizerPresenter.Content = _visualizerControl;
            }

            // lyrics
            if (_userSettings.SidebarIndex == 1 && !_userSettings.IsSidebarOpen)
            {
                LyricsPresenter.Visibility = Visibility.Visible;
                
                _lyricsControl ??= new LyricsLineView()
                {
                    LyricsAlignment = TextAlignment.Center,
                    IsHitTestVisible = false,
                    FontSize = 18,
                };

                _lyricsForegroundBinding ??= XAMLHelper.CreateBinding(
                    nameof(Foreground),
                    this,
                    mode: BindingMode.OneWay);

                _lyricsControl.SetBinding(LyricsView.ForegroundProperty, _lyricsForegroundBinding);

                LyricsPresenter.Content = _lyricsControl;
            }
            else
            {
                LyricsPresenter.Content = null;
                LyricsPresenter.Visibility = Visibility.Collapsed;
            }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);

            UpdateViewLayout();
        }
        private void ArtworkImage_TargetUpdated(object sender, DataTransferEventArgs e)
        {
            if (sender is not Image image)
                return;

            _artworkAspectRatio = GetAspectRatio(image.Source);
            UpdateViewLayout();
        }

        private void UpdateViewLayout()
        {
            double width = ActualWidth;
            double height = ActualHeight;

            if (width <= 0 || height <= 0)
                return;

            InfoBorder.Width = double.NaN;
            InfoBorder.Height = double.NaN;

            double containerAspectRatio = width / height;

            if (containerAspectRatio > _artworkAspectRatio)
            {
                double spareWidth = width - height * _artworkAspectRatio;
                if (spareWidth >= MinInfoWidth)
                {
                    ShowInfo(Dock.Right);
                    InfoBorder.Width = spareWidth;
                    return;
                }
            }
            else
            {
                double spareHeight = height - width / _artworkAspectRatio;
                if (spareHeight >= MinInfoHeight)
                {
                    ShowInfo(Dock.Bottom);
                    InfoBorder.Height = spareHeight;
                    return;
                }
            }

            InfoBorder.Visibility = Visibility.Collapsed;
        }

        private void ShowInfo(Dock dock)
        {
            DockPanel.SetDock(InfoBorder, dock);
            InfoBorder.Visibility = Visibility.Visible;
        }

        private static double GetAspectRatio(ImageSource? source)
        {
            if (source is null || source.Width <= 0 || source.Height <= 0)
                return DefaultAspectRatio;

            return source.Width / source.Height;
        }
    }
    internal enum LayoutMode
    {
        Portrait,
        Square,
        Landscape
    }
}
