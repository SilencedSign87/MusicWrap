using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Data.User.Models;
using MusicWrap.UI.Features.Lyrics.View;
using MusicWrap.UI.Features.Playback.ViewModels;
using MusicWrap.UI.Features.Playback.Views;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Shell.Controls
{
    /// <summary>
    /// Lógica de interacción para SidebarControl.xaml
    /// </summary>
    public partial class SidebarControl : UserControl
    {
        private readonly MusicWrapSettings _userSettings;

        private UIElement? cachedLyricsPage;
        private bool initialized = false;

        public SidebarControl()
        {
            InitializeComponent();
            DataContext = App.Services.GetRequiredService<NowPlayingViewModel>();
            _userSettings = App.Services.GetRequiredService<MusicWrapSettings>();

            Loaded += OnSidebarLoaded;

            LoadIndex(_userSettings.SidebarIndex);
        }

        private void OnSidebarLoaded(object sender, RoutedEventArgs e)
        {
            initialized = false;
            SidebarIndex = _userSettings.SidebarIndex; // should not trigger LoadIndex again, but just in case
        }

        public int SidebarIndex
        {
            get { return (int)GetValue(SidebarIndexProperty); }
            set { SetValue(SidebarIndexProperty, value); }
        }
        public static readonly DependencyProperty SidebarIndexProperty =
            DependencyProperty.Register(nameof(SidebarIndex), typeof(int), typeof(SidebarControl), new PropertyMetadata(0, OnSidebarIndexChanged));


        private static void OnSidebarIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is SidebarControl sidebarControl && e.NewValue is int newIndex)
            {
                sidebarControl.LoadIndex(newIndex);
            }
        }


        private void LoadIndex(int index)
        {
            if (index == _userSettings.SidebarIndex && initialized)
                return;
            
            if (!initialized)
                initialized = true;

            _userSettings.SidebarIndex = index;

            var children = ContentContainer.Children;

            foreach (var item in children)
            {
                if (item is IDisposable disposable)
                    disposable.Dispose();
            }

            ContentContainer.Children.Clear();
            switch (index)
            {
                case 0:
                default:
                    var queuepage = App.Services.GetRequiredService<QueueListPage>();
                    queuepage.VerticalAlignment = VerticalAlignment.Stretch;
                    ContentContainer.Children.Add(queuepage);
                    break;
                case 1:
                    cachedLyricsPage ??= BuildLyricsSection();
                    ContentContainer.Children.Add(cachedLyricsPage!);
                    break;
                case 2:
                    var trackInfoPage = App.Services.GetRequiredService<TrackInformationPage>();
                    trackInfoPage.VerticalAlignment = VerticalAlignment.Stretch;
                    ContentContainer.Children.Add(trackInfoPage);
                    break;
            }
        }

        private UIElement BuildLyricsSection()
        {
            return new LyricsView
            {
                FontSize = 18,
                AllowScroll = true,
                AllowSeek = true,
                ShowToolbar = true,
                LyricsAligment = TextAlignment.Left,
                VerticalAlignment = VerticalAlignment.Stretch,
                LyricsPadding = new Thickness(12),
                LyricsVerticalAlignment = LyricsVerticalAlignment.Top
            };
        }
    }
}
