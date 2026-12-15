using MusicWrap.UI.Controls.Models;
using MusicWrap.UI.Features.Playback.ViewModels;
using MusicWrap.UI.Helpers;
using MusicWrap.UI.Shared.Services;
using System.Collections.Immutable;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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
            if (_viewModel is null || sender is not ListView target || GetSelectedTrackIds().Count == 0) return;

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
            => [.. QueueList.SelectedItems
            .OfType<QueueData>()
            .Select(row => row.TrackId)
            .Distinct()];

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

        #region Drag and Drop
        private QueueData? _dragSourceItem;
        private ListViewItem? _dragSourceContainer;
        private Point _dragStartPoint;
        private QueueData? _dropTargetItem;
        private bool _dropPlaceAfter;
        private bool _isDragging;
        private void QueueList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragSourceItem = null;
            _dragSourceContainer = null;

            var container = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
            if (container?.DataContext is not QueueData item)
                return;
            if (container.IsSelected && QueueList.SelectedItems.Count > 1)
                return;
            
            _dragSourceItem = item;
            _dragSourceContainer = container;
            _dragStartPoint = e.GetPosition(QueueList);
        }

        private void QueueList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging) return;
            _dragSourceItem = null;
            _dragSourceContainer = null;
        }

        private void QueueList_MouseMove(object sender, MouseEventArgs e)
        {
            if (_dragSourceItem is null || _dragSourceContainer is null || _isDragging || e.LeftButton != MouseButtonState.Pressed)
                return;

            var pos = e.GetPosition(QueueList);
            if (Math.Abs(pos.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(pos.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            _isDragging = true;
            _dragSourceContainer.Opacity = 0.4;
            try
            {
                var data = new DataObject(typeof(QueueData), _dragSourceItem);
                DragDrop.DoDragDrop(_dragSourceContainer, data, DragDropEffects.Move);
            }
            finally
            {
                EndDrag();
            }
            e.Handled = true;
        }

        private void QueueList_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.None;
            if (_dragSourceItem is null || !e.Data.GetDataPresent(typeof(QueueData)))
            {
                HideDropIndicator();
                return;
            }

            var container = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
            if (container?.DataContext is not QueueData target || ReferenceEquals(target, _dragSourceItem))
            {
                HideDropIndicator();
                return;
            }

            bool placeAfter = e.GetPosition(container).Y >= container.ActualHeight / 2;

            bool isNoOp = (!placeAfter && target.Index == _dragSourceItem.Index + 1)
                       || (placeAfter && target.Index == _dragSourceItem.Index - 1);
            if (isNoOp)
            {
                HideDropIndicator();
                return;
            }

            _dropTargetItem = target;
            _dropPlaceAfter = placeAfter;

            double top = container.TranslatePoint(new Point(0, 0), QueueList).Y;
            double y = top + (placeAfter ? container.ActualHeight : 0);

            DropIndicator.Margin = new Thickness(6, Math.Max(0, y - 1), 6, 0);
            DropIndicator.Visibility = Visibility.Visible;

            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }

        private void QueueList_DragLeave(object sender, DragEventArgs e)
        {
            var pos = e.GetPosition(QueueList);
            if (pos.X < 0 || pos.Y < 0 || pos.X > QueueList.ActualWidth || pos.Y > QueueList.ActualHeight)
            {
                _dropTargetItem = null;
                HideDropIndicator();
            }
        }

        private void QueueList_Drop(object sender, DragEventArgs e)
        {
            DropIndicator.Visibility = Visibility.Collapsed;

            if (_dragSourceItem is null || _dropTargetItem is null || ReferenceEquals(_dropTargetItem, _dragSourceItem))
            {
                e.Effects = DragDropEffects.None;
                return;
            }

            var request = new TrackReorderRequest(
                _dragSourceItem.TrackId,
                _dropTargetItem.TrackId,
                _dropPlaceAfter);

            if (_viewModel.ReorderTrackCommand.CanExecute(request))
                _viewModel.ReorderTrackCommand.Execute(request);

            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
        private void EndDrag()
        {
            if (_dragSourceContainer is not null)
                _dragSourceContainer.Opacity = 1;

            _dragSourceContainer = null;
            _dragSourceItem = null;
            _dropTargetItem = null;
            _isDragging = false;
            HideDropIndicator();
        }

        private void HideDropIndicator() => DropIndicator.Visibility = Visibility.Collapsed;
        #endregion
    }
}




