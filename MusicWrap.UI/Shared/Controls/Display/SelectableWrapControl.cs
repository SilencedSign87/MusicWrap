using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using MusicWrap.UI.Helpers;

namespace MusicWrap.UI.Controls
{
    #region Delegates and EventArgs
    public delegate void ItemMouseEventHandler(object sender, ItemMouseEventArgs e);
    public class ItemMouseEventArgs : RoutedEventArgs
    {
        internal ItemMouseEventArgs(
            RoutedEvent routedEvent, object item, int index,
            ListBoxItem container, MouseButton button, int clickCount)
            : base(routedEvent)
        {
            Item = item;
            Index = index;
            Container = container;
            Button = button;
            ClickCount = clickCount;
        }

        public object Item { get; private set; }
        public int Index { get; private set; }
        public ListBoxItem Container { get; private set; }
        public MouseButton Button { get; private set; }
        public int ClickCount { get; private set; }
    }
    #endregion
    public class SelectableWrapControl : ListBox
    {
        #region Dependency Properties


        public bool DisableScrolling
        {
            get { return (bool)GetValue(DisableScrollingProperty); }
            set { SetValue(DisableScrollingProperty, value); }
        }

        public static readonly DependencyProperty DisableScrollingProperty =
            DependencyProperty.Register(nameof(DisableScrolling), typeof(bool), typeof(SelectableWrapControl), new PropertyMetadata(true));



        public double MinItemWidth
        {
            get { return (double)GetValue(MinItemWidthProperty); }
            set { SetValue(MinItemWidthProperty, value); }
        }
        public static readonly DependencyProperty MinItemWidthProperty =
            DependencyProperty.Register(nameof(MinItemWidth), typeof(double), typeof(SelectableWrapControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));



        public double HorizontalSpacing
        {
            get { return (double)GetValue(HorizontalSpacingProperty); }
            set { SetValue(HorizontalSpacingProperty, value); }
        }
        public static readonly DependencyProperty HorizontalSpacingProperty =
            DependencyProperty.Register(nameof(HorizontalSpacing), typeof(double), typeof(SelectableWrapControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));



        public double VerticalSpacing
        {
            get { return (double)GetValue(VerticalSpacingProperty); }
            set { SetValue(VerticalSpacingProperty, value); }
        }
        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(nameof(VerticalSpacing), typeof(double), typeof(SelectableWrapControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));



        public object SelectedContent
        {
            get { return (object)GetValue(SelectedContentProperty); }
            set { SetValue(SelectedContentProperty, value); }
        }
        public static readonly DependencyProperty SelectedContentProperty =
            DependencyProperty.Register(nameof(SelectedContent), typeof(object), typeof(SelectableWrapControl), new PropertyMetadata(null));



        public event ItemMouseEventHandler ItemPreviewMouseDown
        {
            add => AddHandler(ItemPreviewMouseDownEvent, value);
            remove => RemoveHandler(ItemPreviewMouseDownEvent, value);
        }
        public static readonly RoutedEvent ItemPreviewMouseDownEvent =
            EventManager.RegisterRoutedEvent(nameof(ItemPreviewMouseDown),
                RoutingStrategy.Tunnel, typeof(ItemMouseEventHandler), typeof(SelectableWrapControl));



        public event ItemMouseEventHandler ItemPreviewMouseUp
        {
            add => AddHandler(ItemPreviewMouseUpEvent, value);
            remove => RemoveHandler(ItemPreviewMouseUpEvent, value);
        }
        public static readonly RoutedEvent ItemPreviewMouseUpEvent =
            EventManager.RegisterRoutedEvent(nameof(ItemPreviewMouseUp),
                RoutingStrategy.Tunnel, typeof(ItemMouseEventHandler), typeof(SelectableWrapControl));



        public event ItemMouseEventHandler ItemDoubleClick
        {
            add => AddHandler(ItemDoubleClickEvent, value);
            remove => RemoveHandler(ItemDoubleClickEvent, value);
        }
        public static readonly RoutedEvent ItemDoubleClickEvent =
           EventManager.RegisterRoutedEvent(nameof(ItemDoubleClick),
               RoutingStrategy.Bubble, typeof(ItemMouseEventHandler), typeof(SelectableWrapControl));



        #endregion

        private readonly DispatcherTimer _pendingDeselectTimer;
        private SelectableWrapPanel? _panel;
        private ListBoxItem? _pendingContainer;
        private ListBoxItem? _pressContainer;
        private bool _pressCandidate;
        private bool _pressIsDoubleClick;

        static SelectableWrapControl()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(SelectableWrapControl),
                new FrameworkPropertyMetadata(typeof(SelectableWrapControl)));
        }

        public SelectableWrapControl()
        {
            SelectionMode = SelectionMode.Single;

            _pendingDeselectTimer = new DispatcherTimer(DispatcherPriority.Normal);
            _pendingDeselectTimer.Tick += OnPendingDeselectTick;

            PreviewMouseDown += OnPreviewMouseDown;
            PreviewMouseUp += OnPreviewMouseUp;
            MouseDoubleClick += OnMouseDoubleClick;
            Loaded += OnControlLoaded;
            Unloaded += OnControlUnloaded;
        }
        protected override DependencyObject GetContainerForItemOverride()
        {
            return new SelectableWrapItem();
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _panel = null;

            ItemsPresenter? presenter = GetTemplateChild("PART_ItemsPresenter") as ItemsPresenter;
            if (presenter == null) return;

            presenter.Loaded += OnItemsPresenterLoaded;
            TryBindPanel(presenter);
        }

        #region Events
        private void OnControlLoaded(object sender, RoutedEventArgs e)
        {
            ItemsPresenter? presenter = GetTemplateChild("PART_ItemsPresenter") as ItemsPresenter;
            if (presenter is not null)
            {
                TryBindPanel(presenter);
            }
        }
        private void OnControlUnloaded(object sender, RoutedEventArgs e)
        {
            StopPendingDeselect();
            ClearPress();
        }
        private void OnItemsPresenterLoaded(object sender, RoutedEventArgs e)
        {
            if (sender is not ItemsPresenter presenter) return;

            if (_panel == null) TryBindPanel(presenter);
            if (_panel != null) presenter.Loaded -= OnItemsPresenterLoaded;
        }

        protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
        {
            if (!DisableScrolling) return;
            e.Handled = true;
            var parent = XAMLHelper.FindAncestor<ScrollViewer>(this);
            if (parent is not null)
            {
                var eventArgs = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                {
                    RoutedEvent = UIElement.MouseWheelEvent
                };

                parent.RaiseEvent(eventArgs);
            }
        }

        private void OnMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            ListBoxItem? container = FindItemContainer(e.OriginalSource as DependencyObject);
            if (container == null) return;

            ItemMouseEventArgs? args = CreateItemArgs(ItemDoubleClickEvent, e, container);
            if (args == null) return;

            RaiseEvent(args);
            if (args.Handled) e.Handled = true;
        }

        private void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            ListBoxItem? container = FindItemContainer(e.OriginalSource as DependencyObject);
            if (container == null) { ClearPress(); return; }

            bool isLeft = e.ChangedButton == MouseButton.Left;
            bool wasSelected = container.IsSelected;

            if (isLeft) StopPendingDeselect();

            _pressContainer = container;
            _pressIsDoubleClick = isLeft && e.ClickCount == 2;
            _pressCandidate = isLeft && !_pressIsDoubleClick && wasSelected;

            ItemMouseEventArgs? args = CreateItemArgs(ItemPreviewMouseDownEvent, e, container);
            if (args != null)
            {
                RaiseEvent(args);
                if (args.Handled) { e.Handled = true; ClearPress(); return; }
            }

            if (!isLeft) ClearPress();
        }

        private void OnPreviewMouseUp(object sender, MouseButtonEventArgs e)
        {
            ListBoxItem? container = FindItemContainer(e.OriginalSource as DependencyObject);
            if (container == null) { ClearPress(); return; }

            bool schedule = e.ChangedButton == MouseButton.Left
                && container == _pressContainer
                && _pressCandidate
                && !_pressIsDoubleClick;

            ItemMouseEventArgs? args = CreateItemArgs(ItemPreviewMouseUpEvent, e, container);
            if (args == null) { ClearPress(); return; }

            RaiseEvent(args);
            if (args.Handled) { e.Handled = true; ClearPress(); return; }

            if (schedule) SchedulePendingDeselect(container);
            ClearPress();
        }

        private void OnPendingDeselectTick(object? sender, EventArgs e)
        {
            ListBoxItem? container = _pendingContainer;
            StopPendingDeselect();
            if (container != null && container.IsSelected)
                SelectedItem = null;
        }
        #endregion

        private void TryBindPanel(ItemsPresenter presenter)
        {
            if (_panel != null || presenter == null) return;

            _panel = FindPanel(presenter);
            if (_panel == null) return;

            SetPanelBinding(_panel, SelectableWrapPanel.MinItemWidthProperty, nameof(MinItemWidth));
            SetPanelBinding(_panel, SelectableWrapPanel.HorizontalSpacingProperty, nameof(HorizontalSpacing));
            SetPanelBinding(_panel, SelectableWrapPanel.VerticalSpacingProperty, nameof(VerticalSpacing));
            SetPanelBinding(_panel, SelectableWrapPanel.SelectedIndexProperty, nameof(SelectedIndex));
            SetPanelBinding(_panel, SelectableWrapPanel.SelectedContentProperty, nameof(SelectedContent));
        }

        private void SetPanelBinding(SelectableWrapPanel panel, DependencyProperty property, string path)
        {
            BindingOperations.SetBinding(panel, property,
                new Binding(path) { Source = this, Mode = BindingMode.OneWay });
        }

        protected override void OnSelectionChanged(SelectionChangedEventArgs e)
        {
            base.OnSelectionChanged(e);
            if (_pendingContainer != null && !_pendingContainer.IsSelected)
                StopPendingDeselect();
        }

        private void SchedulePendingDeselect(ListBoxItem container)
        {
            if (container == null || !container.IsSelected) return;

            _pendingContainer = container;
            _pendingDeselectTimer.Interval =
                TimeSpan.FromMilliseconds(Math.Max(1, GetDoubleClickIntervalMilliseconds()));
            _pendingDeselectTimer.Start();
        }

        private void StopPendingDeselect()
        {
            _pendingDeselectTimer.Stop();
            _pendingContainer = null;
        }

        private void ClearPress()
        {
            _pressContainer = null;
            _pressCandidate = false;
            _pressIsDoubleClick = false;
        }

        private ItemMouseEventArgs? CreateItemArgs(
            RoutedEvent routedEvent, MouseButtonEventArgs e, ListBoxItem container)
        {
            int index = ItemContainerGenerator.IndexFromContainer(container);
            if (index < 0) return null;

            object item = ItemContainerGenerator.ItemFromContainer(container);
            return new ItemMouseEventArgs(routedEvent, item, index, container,
                e.ChangedButton, e.ClickCount);
        }

        private ListBoxItem? FindItemContainer(DependencyObject? source)
        {
            DependencyObject? node = source;
            while (node != null && node != this)
            {
                ListBoxItem? item = node as ListBoxItem;
                if (item != null) return item;

                Visual? visual = node as Visual;
                node = visual != null
                    ? VisualTreeHelper.GetParent(visual)
                    : LogicalTreeHelper.GetParent(node);
            }
            return null;
        }

        private static SelectableWrapPanel? FindPanel(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);

                SelectableWrapPanel? panel = child as SelectableWrapPanel;
                if (panel != null) return panel;

                SelectableWrapPanel? found = FindPanel(child);
                if (found != null) return found;
            }
            return null;
        }

        public static int GetDoubleClickIntervalMilliseconds()
        {
            uint milliseconds = Win32Helper.GetDoubleClickTime();
            return milliseconds == 0 ? 500 : (int)milliseconds;
        }
    }

    internal sealed class SelectableWrapItem : ListBoxItem
    {
        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            // no selection on right click
        }
    }
}
