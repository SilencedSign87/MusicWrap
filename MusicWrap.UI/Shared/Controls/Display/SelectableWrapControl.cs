using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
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

        #endregion

        private SelectableWrapPanel? _panel;

        static SelectableWrapControl()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(SelectableWrapControl),
                new FrameworkPropertyMetadata(typeof(SelectableWrapControl)));
        }

        public SelectableWrapControl()
        {
            SelectionMode = SelectionMode.Single;

            Loaded += OnControlLoaded;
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
    }

    internal sealed class SelectableWrapItem : ListBoxItem
    {
        static SelectableWrapItem()
        {
            DefaultStyleKeyProperty.OverrideMetadata(typeof(SelectableWrapItem),
                new FrameworkPropertyMetadata(typeof(SelectableWrapItem)));
        }
        protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
        {
            // no selection on right click
        }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            if (IsSelected)
            {
                e.Handled = true;
                Focus();
                IsSelected = false;
                return;
            }

            if (IsInteractiveSource(e.OriginalSource as DependencyObject))
            {
                e.Handled = true;
                return;
            }

            base.OnMouseLeftButtonDown(e);
        }

        private bool IsInteractiveSource(DependencyObject? source)
        {
            DependencyObject? node = source;
            while (node is not null && !ReferenceEquals(node, this))
            {
                if (node is ButtonBase or TextBoxBase or PasswordBox or Selector
                    or Slider or ScrollBar or Thumb or MenuItem or TreeViewItem
                    or DataGrid or DatePicker or Calendar or Hyperlink)
                {
                    return true;
                }

                node = node is Visual visual
                    ? VisualTreeHelper.GetParent(visual) ?? LogicalTreeHelper.GetParent(node)
                    : LogicalTreeHelper.GetParent(node);
            }

            return false;
        }
    }
}
