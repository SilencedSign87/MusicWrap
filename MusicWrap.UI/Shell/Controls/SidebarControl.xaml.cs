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
        private bool isInitialized = false;

        public SidebarControl()
        {
            InitializeComponent();
            DataContext = App.Services.GetRequiredService<NowPlayingViewModel>();
            _userSettings = App.Services.GetRequiredService<MusicWrapSettings>();

            LoadIndex(_userSettings.SidebarIndex);
        }

        private void ShellTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sender is TabControl tabControl)
            {
                var index = tabControl.SelectedIndex;
                LoadIndex(index);
            }
        }

        private void LoadIndex(int index)
        {
            if (index == _userSettings.SidebarIndex && isInitialized)
                return;
            
            if (!isInitialized)
                isInitialized = true;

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
