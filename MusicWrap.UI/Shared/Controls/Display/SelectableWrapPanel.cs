using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MusicWrap.UI.Controls
{
    public class SelectableWrapPanel : Panel
    {
        private readonly ContentPresenter _detailPresenter;
        private bool _detailAttached = false;

        public SelectableWrapPanel()
        {
            _detailPresenter = new ContentPresenter()
            {
                HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch,
                VerticalAlignment = System.Windows.VerticalAlignment.Stretch
            };

            //AddVisualChild(_detailPresenter);
            Loaded += SelectableWrapPanel_Loaded;
        }

        private void SelectableWrapPanel_Loaded(object sender, RoutedEventArgs e)
        {
            EnsureDetailPresenterAttached();
        }

        #region Dependency Properties


        public double HorizontalSpacing
        {
            get { return (double)GetValue(HorizontalSpacingProperty); }
            set { SetValue(HorizontalSpacingProperty, value); }
        }
        public static readonly DependencyProperty HorizontalSpacingProperty =
            DependencyProperty.Register(nameof(HorizontalSpacing), typeof(double), typeof(SelectableWrapPanel),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));



        public double VerticalSpacing
        {
            get { return (double)GetValue(VerticalSpacingProperty); }
            set { SetValue(VerticalSpacingProperty, value); }
        }
        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(nameof(VerticalSpacing), typeof(double), typeof(SelectableWrapPanel),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));




        public double MinItemWidth
        {
            get { return (double)GetValue(MinItemWidthProperty); }
            set { SetValue(MinItemWidthProperty, value); }
        }
        public static readonly DependencyProperty MinItemWidthProperty =
            DependencyProperty.Register(nameof(MinItemWidth), typeof(double), typeof(SelectableWrapPanel),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));



        public int SelectedIndex
        {
            get { return (int)GetValue(SelectedIndexProperty); }
            set { SetValue(SelectedIndexProperty, value); }
        }
        public static readonly DependencyProperty SelectedIndexProperty =
            DependencyProperty.Register(nameof(SelectedIndex), typeof(int), typeof(SelectableWrapPanel), new PropertyMetadata(-1, onDetailSourceChanged));


        public object SelectedContent
        {
            get { return (object)GetValue(SelectedContentProperty); }
            set { SetValue(SelectedContentProperty, value); }
        }
        public static readonly DependencyProperty SelectedContentProperty =
            DependencyProperty.Register(nameof(SelectedContent), typeof(object), typeof(SelectableWrapPanel), new PropertyMetadata(null, onDetailSourceChanged));


        private static void onDetailSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var panel = (SelectableWrapPanel)d;
            panel.SyncDetailPresenter();
            panel.InvalidateMeasure();
        }


        #endregion
        private bool HasDetail
        {
            get
            {
                return SelectedIndex >= 0
                    && SelectedIndex < base.VisualChildrenCount
                    && SelectedContent != null;
            }
        }

        private void EnsureDetailPresenterAttached()
        {
            if (_detailAttached) return;
            AddVisualChild(_detailPresenter);
            _detailAttached = true;
            InvalidateMeasure();
        }

        private void SyncDetailPresenter()
        {
            _detailPresenter.Content = HasDetail ? SelectedContent : null;
            _detailPresenter.Visibility = HasDetail ? Visibility.Visible : Visibility.Collapsed;
        }

        protected override int VisualChildrenCount
        {
            get { return base.VisualChildrenCount + (_detailAttached ? 1 : 0); }
        }

        protected override Visual GetVisualChild(int index)
        {
            int itemCount = base.VisualChildrenCount;
            int totalCount = itemCount + (_detailAttached ? 1 : 0);

            if (index < 0 || index >= totalCount)
                throw new ArgumentOutOfRangeException(nameof(index));

            return index < itemCount
                ? base.GetVisualChild(index)
               : _detailPresenter;
        }
        private int GetColumnCount(double width, int itemCount)
        {
            if (itemCount <= 0) return 1;
            if (double.IsInfinity(width) || width <= 0) return itemCount;

            double denominator = MinItemWidth + HorizontalSpacing;
            if (denominator <= 0) return itemCount;

            return Math.Max(1, (int)((width + HorizontalSpacing) / denominator));
        }

        private double GetItemWidth(double width, int columns)
        {
            if (double.IsInfinity(width) || width <= 0) return MinItemWidth;
            return (width - (columns - 1) * HorizontalSpacing) / columns;
        }

        private double GetDesiredWidth(double width, int columns)
        {
            if (width > 0 && !double.IsInfinity(width)) return width;
            return columns * MinItemWidth + (columns - 1) * HorizontalSpacing;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int totalItems = InternalChildren.Count;
            SyncDetailPresenter();
            if (totalItems == 0) return new Size();

            double panelWidth = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
            int columns = GetColumnCount(panelWidth, totalItems);
            double itemWidth = GetItemWidth(panelWidth, columns);
            double desiredWidth = GetDesiredWidth(panelWidth, columns);

            double totalHeight = 0;
            int index = 0;

            while (index < totalItems)
            {
                int itemInRow = Math.Min(columns, totalItems - index);
                double rowHeight = 0;

                for (int i = 0; i < itemInRow; i++)
                {
                    var child = InternalChildren[index + i];
                    child.Measure(new Size(itemWidth, double.PositiveInfinity));
                    rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
                }

                totalHeight += rowHeight;

                bool selectedInRow = HasDetail && SelectedIndex >= index && SelectedIndex < index + itemInRow;

                if (selectedInRow)
                {
                    _detailPresenter.Measure(new Size(desiredWidth, double.PositiveInfinity));
                    totalHeight += VerticalSpacing + _detailPresenter.DesiredSize.Height;
                }

                if (index + itemInRow < totalItems)
                    totalHeight += VerticalSpacing;

                index += itemInRow;
            }

            return new Size(desiredWidth, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int totalItems = InternalChildren.Count;
            if (totalItems == 0)
            {
                _detailPresenter.Arrange(new Rect(0, 0, 0, 0));
                return finalSize;
            }

            int columns = GetColumnCount(finalSize.Width, totalItems);
            double itemWidth = GetItemWidth(finalSize.Width, columns);
            double desiredWidth = GetDesiredWidth(finalSize.Width, columns);

            double y = 0;
            int index = 0;
            bool detailArranged = false;

            while (index < totalItems)
            {
                int itemsInRow = Math.Min(columns, totalItems - index);
                double rowHeight = 0;

                for (int i = 0; i < itemsInRow; i++)
                    rowHeight = Math.Max(rowHeight, InternalChildren[index + i].DesiredSize.Height);

                for (int i = 0; i < itemsInRow; i++)
                {
                    double x = i * (itemWidth + HorizontalSpacing);
                    InternalChildren[index + i].Arrange(new Rect(x, y, itemWidth, rowHeight));
                }

                y += rowHeight;

                bool selectedInRow = HasDetail
                    && SelectedIndex >= index
                    && SelectedIndex < index + itemsInRow;

                if (selectedInRow)
                {
                    y += VerticalSpacing;
                    double detailHeight = _detailPresenter.DesiredSize.Height;
                    _detailPresenter.Arrange(new Rect(0, y, desiredWidth, detailHeight));
                    y += detailHeight;
                    detailArranged = true;
                }

                if (index + itemsInRow < totalItems)
                    y += VerticalSpacing;

                index += itemsInRow;
            }

            if (!detailArranged)
                _detailPresenter.Arrange(new Rect(0, 0, 0, 0));

            return finalSize;
        }
    }
}
