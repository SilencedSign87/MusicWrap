using ManagedBass;
using Microsoft.Extensions.DependencyInjection;
using MusicWrap.Core.Services.Library;
using MusicWrap.Core.Services.Playback;
using MusicWrap.UI.Controls;
using MusicWrap.UI.Helpers;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ICommand = System.Windows.Input.ICommand;

namespace MusicWrap.UI.Controls.Models
{
    /// <summary>
    /// Lógica de interacción para TracksView.xaml
    /// </summary>
    public partial class TracksView : UserControl
    {
        private readonly MusicPlayerService _musicPlayerService;
        private Point _dragStartPoint;
        private TrackRowItem? _draggedItem;
        private IEnumerable<TrackRowItem>? _itemsSource;
        private INotifyCollectionChanged? _itemsSourceCollection;
        private CollectionViewSource? _collectionViewSource;
        private bool _playerEventsAttached;
        private int _lastAutoScrolledIndex = 2;
        private readonly List<int> _orderedSelectedIds = [];

        public TracksView()
        {
            InitializeComponent();
            _musicPlayerService = App.Services.GetRequiredService<MusicPlayerService>();

            Loaded += TracksView_Loaded;
            Unloaded += TracksView_Unloaded;

            RefreshPlaybackIndicator();

        }

        #region Dependency Properties

        public static readonly DependencyProperty ItemsSourceProperty =
            DependencyProperty.Register(
                nameof(ItemsSource),
                typeof(IEnumerable<TrackRowItem>),
                typeof(TracksView),
                new PropertyMetadata(null, ItemsSource_PropertyChanged));

        public IEnumerable<TrackRowItem>? ItemsSource
        {
            get => (IEnumerable<TrackRowItem>?)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        private static void ItemsSource_PropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not TracksView tracksView)
                return;

            tracksView.UnsubscribeFromItemsSource();
            tracksView.AttachItemsSource(e.NewValue as IEnumerable<TrackRowItem>);
            tracksView.RefreshItemsSource();
        }
        private void AttachItemsSource(IEnumerable<TrackRowItem>? source)
        {
            _itemsSource = source;
            _itemsSourceCollection = _itemsSource as INotifyCollectionChanged;
            if (_itemsSourceCollection != null)
                _itemsSourceCollection.CollectionChanged += ItemsSource_CollectionChanged;
        }

        private void ItemsSource_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            RefreshItemsSource();
        }

        private void RefreshItemsSource()
        {
            if (_itemsSource is null)
            {
                _collectionViewSource = null;
                TracksList.ItemsSource = null;
                return;
            }

            if (_collectionViewSource != null)
            {
                _collectionViewSource.View.Filter = null;
            }

            var viewSource = new CollectionViewSource
            {
                Source = _itemsSource
            };

            if (GroupByDisk)
            {
                viewSource.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TrackRowItem.DiskNumber)));
            }

            _collectionViewSource = viewSource;
            TracksList.ItemsSource = viewSource.View;
            UpdateEffectiveColumnFlowMinItems();
        }

        private void UnsubscribeFromItemsSource()
        {
            if (_itemsSourceCollection != null)
            {
                _itemsSourceCollection.CollectionChanged -= ItemsSource_CollectionChanged;
            }

            _itemsSourceCollection = null;
            _itemsSource = null;
        }

        public static readonly DependencyProperty VisualModeProperty =
            DependencyProperty.Register(
                nameof(VisualMode),
                typeof(TrackVisualMode),
                typeof(TracksView),
                new PropertyMetadata(TrackVisualMode.CompactNoCover));

        public TrackVisualMode VisualMode
        {
            get => (TrackVisualMode)GetValue(VisualModeProperty);
            set => SetValue(VisualModeProperty, value);
        }

        public static readonly DependencyProperty IndexModeProperty =
            DependencyProperty.Register(
                nameof(IndexMode),
                typeof(TrackIndexDisplayMode),
                typeof(TracksView),
                new PropertyMetadata(TrackIndexDisplayMode.TrackNumber));

        public TrackIndexDisplayMode IndexMode
        {
            get => (TrackIndexDisplayMode)GetValue(IndexModeProperty);
            set => SetValue(IndexModeProperty, value);
        }

        public static readonly DependencyProperty UseColumnFlowPanelProperty =
            DependencyProperty.Register(
                nameof(UseColumnFlowPanel),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false));

        public bool UseColumnFlowPanel
        {
            get => (bool)GetValue(UseColumnFlowPanelProperty);
            set => SetValue(UseColumnFlowPanelProperty, value);
        }

        public static readonly DependencyProperty ColumnFlowColumnsProperty =
            DependencyProperty.Register(
                nameof(ColumnFlowColumns),
                typeof(int),
                typeof(TracksView),
                new PropertyMetadata(0));

        public int ColumnFlowColumns
        {
            get => (int)GetValue(ColumnFlowColumnsProperty);
            set => SetValue(ColumnFlowColumnsProperty, value);
        }

        private static readonly DependencyPropertyKey EffectiveColumnFlowMinItemsPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(EffectiveColumnFlowMinItems),
                typeof(int),
                typeof(TracksView),
                new PropertyMetadata(0));

        public static readonly DependencyProperty EffectiveColumnFlowMinItemsProperty =
            EffectiveColumnFlowMinItemsPropertyKey.DependencyProperty;

        public int EffectiveColumnFlowMinItems => (int)GetValue(EffectiveColumnFlowMinItemsProperty);

        public static readonly DependencyProperty ColumnFlowMinColumnWidthProperty =
            DependencyProperty.Register(
                nameof(ColumnFlowMinColumnWidth),
                typeof(double),
                typeof(TracksView),
                new PropertyMetadata(ColumnFlowPanel.DefaultMinColumnWidth));

        public double ColumnFlowMinColumnWidth
        {
            get => (double)GetValue(ColumnFlowMinColumnWidthProperty);
            set => SetValue(ColumnFlowMinColumnWidthProperty, value);
        }

        public static readonly DependencyProperty ColumnFlowMaxColumnsProperty =
            DependencyProperty.Register(
                nameof(ColumnFlowMaxColumns),
                typeof(int),
                typeof(TracksView),
                new PropertyMetadata(0));

        public int ColumnFlowMaxColumns
        {
            get => (int)GetValue(ColumnFlowMaxColumnsProperty);
            set => SetValue(ColumnFlowMaxColumnsProperty, value);
        }

        public static readonly DependencyProperty ColumnFlowMinItemsProperty =
            DependencyProperty.Register(
                nameof(ColumnFlowMinItems),
                typeof(int),
                typeof(TracksView),
                new PropertyMetadata(0, ColumnFlowMinItems_PropertyChanged));
        public int ColumnFlowMinItems
        {
            get => (int)GetValue(ColumnFlowMinItemsProperty);
            set => SetValue(ColumnFlowMinItemsProperty, value);
        }
        private static void ColumnFlowMinItems_PropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TracksView tracksView)
                tracksView.UpdateEffectiveColumnFlowMinItems();
        }



        public static readonly DependencyProperty SelectionModeProperty =
            DependencyProperty.Register(
                nameof(SelectionMode),
                typeof(SelectionMode),
                typeof(TracksView),
                new PropertyMetadata(SelectionMode.Extended));

        public SelectionMode SelectionMode
        {
            get => (SelectionMode)GetValue(SelectionModeProperty);
            set => SetValue(SelectionModeProperty, value);
        }

        public static readonly DependencyProperty SelectedTrackIdsProperty =
            DependencyProperty.Register(
                nameof(SelectedTrackIds),
                typeof(IList<int>),
                typeof(TracksView),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        public IList<int>? SelectedTrackIds
        {
            get => (IList<int>?)GetValue(SelectedTrackIdsProperty);
            set => SetValue(SelectedTrackIdsProperty, value);
        }

        public static readonly DependencyProperty IsReorderEnabledProperty =
            DependencyProperty.Register(
                nameof(IsReorderEnabled),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false));

        public bool IsReorderEnabled
        {
            get => (bool)GetValue(IsReorderEnabledProperty);
            set => SetValue(IsReorderEnabledProperty, value);
        }

        public static readonly DependencyProperty ReorderRequestedCommandProperty =
            DependencyProperty.Register(
                nameof(ReorderRequestedCommand),
                typeof(ICommand),
                typeof(TracksView),
                new PropertyMetadata(null));

        public ICommand? ReorderRequestedCommand
        {
            get => (ICommand?)GetValue(ReorderRequestedCommandProperty);
            set => SetValue(ReorderRequestedCommandProperty, value);
        }

        public static readonly DependencyProperty RemoveRequestedCommandProperty =
            DependencyProperty.Register(
                nameof(RemoveRequestedCommand),
                typeof(ICommand),
                typeof(TracksView),
                new PropertyMetadata(null));

        public ICommand? RemoveRequestedCommand
        {
            get => (ICommand?)GetValue(RemoveRequestedCommandProperty);
            set => SetValue(RemoveRequestedCommandProperty, value);
        }

        public static readonly DependencyProperty TrackActivatedCommandProperty =
            DependencyProperty.Register(
                nameof(TrackActivatedCommand),
                typeof(ICommand),
                typeof(TracksView),
                new PropertyMetadata(null));

        public ICommand? TrackActivatedCommand
        {
            get => (ICommand?)GetValue(TrackActivatedCommandProperty);
            set => SetValue(TrackActivatedCommandProperty, value);
        }

        public static readonly DependencyProperty CurrentTrackIdProperty =
            DependencyProperty.Register(
                nameof(CurrentTrackId),
                typeof(int),
                typeof(TracksView),
                new PropertyMetadata(0));

        public int CurrentTrackId
        {
            get => (int)GetValue(CurrentTrackIdProperty);
            set => SetValue(CurrentTrackIdProperty, value);
        }

        public static readonly DependencyProperty IsPlaybackActiveProperty =
            DependencyProperty.Register(
                nameof(IsPlaybackActive),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false));

        public bool IsPlaybackActive
        {
            get => (bool)GetValue(IsPlaybackActiveProperty);
            set => SetValue(IsPlaybackActiveProperty, value);
        }

        public static readonly DependencyProperty IsMouseWheelScrollEnabledProperty =
            DependencyProperty.Register(
                nameof(IsMouseWheelScrollEnabled),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false));

        public bool IsMouseWheelScrollEnabled
        {
            get => (bool)GetValue(IsMouseWheelScrollEnabledProperty);
            set => SetValue(IsMouseWheelScrollEnabledProperty, value);
        }

        public static readonly DependencyProperty AllTrackIdsProperty =
            DependencyProperty.Register(
                nameof(AllTrackIds),
                typeof(IEnumerable<int>),
                typeof(TracksView),
                new PropertyMetadata(null));

        public IEnumerable<int>? AllTrackIds
        {
            get => (IEnumerable<int>?)GetValue(AllTrackIdsProperty);
            set => SetValue(AllTrackIdsProperty, value);
        }

        public static readonly DependencyProperty GroupByDiskProperty =
            DependencyProperty.Register(
                nameof(GroupByDisk),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false, GroupByDisk_PropertyChanged));

        public bool GroupByDisk
        {
            get => (bool)GetValue(GroupByDiskProperty);
            set => SetValue(GroupByDiskProperty, value);
        }

        public static readonly DependencyProperty AutoScrollToCurrentTrackProperty =
            DependencyProperty.Register(
                nameof(AutoScrollToCurrentTrack),
                typeof(bool),
                typeof(TracksView),
                new PropertyMetadata(false));
        public bool AutoScrollToCurrentTrack
        {
            get => (bool)GetValue(AutoScrollToCurrentTrackProperty);
            set => SetValue(AutoScrollToCurrentTrackProperty, value);
        }

        public static readonly DependencyProperty SelectedBackgroundProperty =
            DependencyProperty.Register(
                nameof(SelectedBackground),
                typeof(Brush),
                typeof(TracksView),
                new PropertyMetadata(null));
        public Brush? SelectedBackground
        {
            get => (Brush?)GetValue(SelectedBackgroundProperty);
            set => SetValue(SelectedBackgroundProperty, value);
        }
        public static readonly DependencyProperty SelectedForegroundProperty =
            DependencyProperty.Register(
                nameof(SelectedForeground),
                typeof(Brush),
                typeof(TracksView),
                new PropertyMetadata(null));
        public Brush? SelectedForeground
        {
            get => (Brush?)GetValue(SelectedForegroundProperty);
            set => SetValue(SelectedForegroundProperty, value);
        }

        #endregion
        private void UpdateEffectiveColumnFlowMinItems()
        {
            int totalItems = 0;
            if (_itemsSource is System.Collections.ICollection collection)
                totalItems = collection.Count;
            else if (_itemsSource is not null)
                foreach (var _ in _itemsSource) totalItems++;

            int effective = totalItems > ColumnFlowMinItems ? 0 : ColumnFlowMinItems;
            SetValue(EffectiveColumnFlowMinItemsPropertyKey, effective);
        }

        private static void GroupByDisk_PropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is TracksView tracksView)
            {
                tracksView.RefreshItemsSource();
            }
        }

        private void TracksList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SelectedTrackIds == null)
            {
                return;
            }

            // process removed items
            foreach (var item in e.RemovedItems.OfType<TrackRowItem>())
            {
                _orderedSelectedIds.Remove(item.Id);
            }
            // process added items
            foreach (var item in e.AddedItems.OfType<TrackRowItem>())
            {
                if (!_orderedSelectedIds.Contains(item.Id))
                {
                    _orderedSelectedIds.Add(item.Id);
                }
            }
            // push dp
            if (!ListsEqual(SelectedTrackIds, _orderedSelectedIds))
            {
                SelectedTrackIds = _orderedSelectedIds;
            }
        }
        private void TracksList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            InvokeSelectedTrack();
        }

        private void TracksList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                InvokeSelectedTrack();
                e.Handled = true;
            }
        }

        private void InvokeSelectedTrack()
        {
            if (TracksList.SelectedItem is not TrackRowItem row)
            {
                return;
            }

            if (TrackActivatedCommand?.CanExecute(row.Id) == true)
            {
                TrackActivatedCommand.Execute(row.Id);
                return;
            }

            var alltracks = _itemsSource?.Select(t => t.Id).ToList() ?? [];
            //Debug.WriteLine($"[TracksView {GetHashCode()}] Invoking track: {row.Id}, All tracks: {string.Join(", ", alltracks)}");

            _musicPlayerService.SetQueue(alltracks);
            _musicPlayerService.PlayTrack(row.Id);
        }

        private void TracksList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (IsMouseWheelScrollEnabled)
            {
                return;
            }

            // avoid scroll lock
            e.Handled = true;

            var forwarded = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = this
            };

            RaiseEvent(forwarded);
        }

        private void TracksList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            try
            {
                var listBoxItem = XAMLHelper.FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
                if (listBoxItem == null)
                {
                    return;
                }

                if (!listBoxItem.IsSelected)
                {
                    if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.None)
                    {
                        TracksList.SelectedItems.Clear();
                    }

                    listBoxItem.IsSelected = true;
                }
            }
            catch
            {
                // ignore exceptions, just in case
            }
        }

        public List<int> GetSelectedTrackIds()
        {
            var selectedTrackIds = TracksList.SelectedItems
                .OfType<TrackRowItem>()
                .Select(track => track.Id)
                .ToList();

            if (!ListsEqual(SelectedTrackIds, _orderedSelectedIds))
            {
                SelectedTrackIds?.Clear();
                foreach (var id in _orderedSelectedIds)
                {
                    SelectedTrackIds?.Add(id);
                }
            }
            return new List<int>(_orderedSelectedIds);
        }

        private void TracksList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (!IsReorderEnabled)
            {
                return;
            }

            _dragStartPoint = e.GetPosition(TracksList);
            _draggedItem = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject)?.DataContext as TrackRowItem;
        }

        private void TracksList_MouseMove(object sender, MouseEventArgs e)
        {
            if (!IsReorderEnabled || e.LeftButton != MouseButtonState.Pressed || _draggedItem is null)
            {
                return;
            }

            var current = e.GetPosition(TracksList);
            var delta = _dragStartPoint - current;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            DragDrop.DoDragDrop(TracksList, _draggedItem, DragDropEffects.Move);
        }

        private void TracksList_DragOver(object sender, DragEventArgs e)
        {
            if (!IsReorderEnabled)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }

            e.Effects = e.Data.GetDataPresent(typeof(TrackRowItem))
                ? DragDropEffects.Move
                : DragDropEffects.None;
            e.Handled = true;
        }

        private void TracksList_Drop(object sender, DragEventArgs e)
        {
            if (!IsReorderEnabled)
            {
                return;
            }

            if (!e.Data.GetDataPresent(typeof(TrackRowItem)))
            {
                return;
            }

            var source = e.Data.GetData(typeof(TrackRowItem)) as TrackRowItem;
            var targetRow = XAMLHelper.FindAncestor<ListViewItem>(e.OriginalSource as DependencyObject);
            var target = targetRow?.DataContext as TrackRowItem;

            if (source is null || targetRow is null || target is null || source.Id == target.Id)
            {
                return;
            }

            var position = e.GetPosition(targetRow);
            var placeAfter = position.Y > (targetRow.ActualHeight / 2d);

            var request = new TrackReorderRequest(source.Id, target.Id, placeAfter);
            if (ReorderRequestedCommand?.CanExecute(request) == true)
            {
                ReorderRequestedCommand.Execute(request);
            }

            _draggedItem = null;
        }

        private void TracksView_Loaded(object sender, RoutedEventArgs e)
        {
            if (_playerEventsAttached) return;

            _musicPlayerService.TrackChanged += MusicPlayerService_TrackChanged;
            _musicPlayerService.PlaybackStateChanged += MusicPlayerService_PlaybackStateChanged;
            _playerEventsAttached = true;

            // re-hidrate
            if (_itemsSource is null && ItemsSource is not null)
            {
                AttachItemsSource(ItemsSource);
                RefreshItemsSource();
            }

            RefreshPlaybackIndicator();
        }

        private void TracksView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (!_playerEventsAttached)
            {
                UnsubscribeFromItemsSource();
                return;
            }

            _musicPlayerService.TrackChanged -= MusicPlayerService_TrackChanged;
            _musicPlayerService.PlaybackStateChanged -= MusicPlayerService_PlaybackStateChanged;
            _playerEventsAttached = false;
            UnsubscribeFromItemsSource();
        }

        private void MusicPlayerService_TrackChanged(object? sender, string e)
        {
            RefreshPlaybackIndicator();
        }

        private void MusicPlayerService_PlaybackStateChanged(object? sender, PlaybackState e)
        {
            // Only refresh indicator if track selection changed, not just playback state
            CurrentTrackId = _musicPlayerService.CurrentTrackId;
            IsPlaybackActive = _musicPlayerService.CurrentIndex >= 0;
        }

        private void RefreshPlaybackIndicator()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(RefreshPlaybackIndicator);
                return;
            }

            CurrentTrackId = _musicPlayerService.CurrentTrackId;
            IsPlaybackActive = _musicPlayerService.CurrentIndex >= 0;

            if (AutoScrollToCurrentTrack)
            {
                ScrollToCurrentTrack();
            }
        }

        private void ScrollToCurrentTrack()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!AutoScrollToCurrentTrack)
                {
                    return;
                }

                int index = _musicPlayerService.CurrentIndex;
                if (index < 0 || index >= TracksList.Items.Count)
                {
                    return;
                }

                if (_lastAutoScrolledIndex == index)
                {
                    return;
                }

                var item = TracksList.Items[index];
                TracksList.UpdateLayout();
                TracksList.ScrollIntoView(item);

                if (TracksList.ItemContainerGenerator.ContainerFromItem(item) is FrameworkElement container)
                {
                    container.BringIntoView();
                }

                _lastAutoScrolledIndex = index;
            }), System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
        private static bool ListsEqual(IList<int>? a, List<int> b)
        {
            if (a is null || a.Count != b.Count) return false;
            for (int i = 0; i < b.Count; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}




