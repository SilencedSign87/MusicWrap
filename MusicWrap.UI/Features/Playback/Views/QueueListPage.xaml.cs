using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MusicWrap.UI.Features.Playback.ViewModels;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.Shared.Services;

namespace MusicWrap.UI.Features.Playback.Views
{
    public partial class QueueListPage : UserControl
    {
        private readonly QueueViewModel _viewModel;
        private readonly ContextMenuFactory _menuFactory;
        public QueueListPage(QueueViewModel queueViewModel, ContextMenuFactory menuFactory)
        {
            InitializeComponent();
            _menuFactory = menuFactory;
            _viewModel = queueViewModel;
            DataContext = queueViewModel;
        }

        #region Dependency Properties
        public bool ShowToolbar
        {
            get { return (bool)GetValue(ShowToolbarProperty); }
            set { SetValue(ShowToolbarProperty, value); }
        }

        public static readonly DependencyProperty ShowToolbarProperty =
            DependencyProperty.Register(nameof(ShowToolbar), typeof(bool), typeof(QueueListPage), new PropertyMetadata(true));

        #endregion

        private void ListBox_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            if (_viewModel is null || sender is not ListView target) return;

            var menu = new ContextMenu();
            ContextMenuFactory.AddMenuItem(menu, "Play now", "\uE768", () => _viewModel.PlaySelectedQueueCommand.Execute(null));
            ContextMenuFactory.AddMenuItem(menu, "Move to next", "\xE97A", () => _viewModel.PlayNextSelectedCommand.Execute(null));
            ContextMenuFactory.AddMenuItem(menu, "Move to last", "\xEE35", () => _viewModel.MoveSelectedQueueToLastCommand.Execute(null));
            ContextMenuFactory.AddMenuItem(menu, "Remove", "\uE738", () => _viewModel.RemoveSelectedQueueCommand.Execute(null));

            _menuFactory.Populate(
                menu.Items,
                GetSelectedTrackIds,
                ContextMenuType.AddToPlaylist | ContextMenuType.TrackProperties | ContextMenuType.ShowInExplorer);

            e.Handled = true;
            target.ContextMenu = menu;
            menu.IsOpen = true;
        }
        private List<int> GetSelectedTrackIds()
            => QueueList.SelectedItems
            .OfType<QueueData>()
            .Select(row => row.TrackId)
            .Distinct()
            .ToList();

        private void ListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _viewModel.SelectedQueueIndices.Clear();

            foreach (var row in QueueList.SelectedItems.OfType<QueueData>())
                _viewModel.SelectedQueueIndices.Add(row.Index);
        }

        private void QueueList_PreviewMouseRightButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var container = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
            if (container is null || container.IsSelected)
                return;

            if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.None)
                QueueList.UnselectAll();

            container.IsSelected = true;
        }

        private void QueueList_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            var container = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
            if (container is null || container is not { DataContext: QueueData data } entry)
                return;

            if (_viewModel.PlayIndicesCommand.CanExecute([data.Index]))
                _viewModel.PlayIndicesCommand.Execute([data.Index]);
        }
    }
}




