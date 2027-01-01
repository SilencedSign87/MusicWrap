using MusicWrap.Core.Services.Stats;
using MusicWrap.UI.Controls.Models;
using MusicWrap.UI.Features.Stats.ViewModels;
using MusicWrap.UI.Shared.Services;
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

namespace MusicWrap.UI.Features.Stats.View
{
    /// <summary>
    /// Lógica de interacción para StatsPage.xaml
    /// </summary>
    public partial class StatsPage : UserControl
    {
        private readonly StatsViewModel _viewModel;
        private readonly ContextMenuFactory _menuFactory;

        public StatsPage(StatsViewModel viewmodel, ContextMenuFactory contextMenuFactory)
        {
            InitializeComponent();
            DataContext = viewmodel;
            _viewModel = viewmodel;
            _menuFactory = contextMenuFactory;
        }

        private void OnHistoryTrackButtonContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is not Button { DataContext: PlaybackHistoryEntryShow entry } target) return;

            var menu = _menuFactory.Create(
                () => [entry.TrackIndex],
                ContextMenuType.Playback | ContextMenuType.AddToQueue | ContextMenuType.AddToPlaylist | ContextMenuType.TrackProperties | ContextMenuType.ShowInExplorer
                );

            e.Handled = true;
            target.ContextMenu = menu;
            menu.IsOpen = true;
        }

        private void OnTopTrackButtonContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (sender is not Button { DataContext: TrackStatShow entry } target) return;
            var menu = _menuFactory.Create(
                () => [entry.TrackId],
                ContextMenuType.Playback | ContextMenuType.AddToQueue | ContextMenuType.AddToPlaylist | ContextMenuType.TrackProperties | ContextMenuType.ShowInExplorer
                );

            e.Handled = true;
            target.ContextMenu = menu;
            menu.IsOpen = true;
        }
    }
}
