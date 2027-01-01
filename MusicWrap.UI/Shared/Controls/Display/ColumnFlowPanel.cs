using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Controls
{
    public class ColumnFlowPanel : Panel
    {
        public const double DefaultMinColumnWidth = 240.0;

        public static readonly DependencyProperty ColumnsProperty =
            DependencyProperty.Register(
                nameof(Columns),
                typeof(int),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public int Columns
        {
            get => (int)GetValue(ColumnsProperty);
            set => SetValue(ColumnsProperty, value);
        }

        public static readonly DependencyProperty MinColumnWidthProperty =
            DependencyProperty.Register(
                nameof(MinColumnWidth),
                typeof(double),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    DefaultMinColumnWidth,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double MinColumnWidth
        {
            get => (double)GetValue(MinColumnWidthProperty);
            set => SetValue(MinColumnWidthProperty, value);
        }

        public static readonly DependencyProperty HorizontalSpacingProperty =
            DependencyProperty.Register(
                nameof(HorizontalSpacing),
                typeof(double),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double HorizontalSpacing
        {
            get => (double)GetValue(HorizontalSpacingProperty);
            set => SetValue(HorizontalSpacingProperty, value);
        }

        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(
                nameof(VerticalSpacing),
                typeof(double),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    0.0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public double VerticalSpacing
        {
            get => (double)GetValue(VerticalSpacingProperty);
            set => SetValue(VerticalSpacingProperty, value);
        }

        public static readonly DependencyProperty MaxColumnsProperty =
            DependencyProperty.Register(
                nameof(MaxColumns),
                typeof(int),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public int MaxColumns
        {
            get => (int)GetValue(MaxColumnsProperty);
            set => SetValue(MaxColumnsProperty, value);
        }

        public static readonly DependencyProperty MinItemsForMultipleColumnsProperty =
            DependencyProperty.Register(
                nameof(MinItemsForMultipleColumns),
                typeof(int),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    0,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

        public int MinItemsForMultipleColumns
        {
            get => (int)GetValue(MinItemsForMultipleColumnsProperty);
            set => SetValue(MinItemsForMultipleColumnsProperty, value);
        }

        // fixed height for each item
        public double ItemHeight
        {
            get { return (double)GetValue(ItemHeightProperty); }
            set { SetValue(ItemHeightProperty, value); }
        }

        public static readonly DependencyProperty ItemHeightProperty =
            DependencyProperty.Register(
                nameof(ItemHeight),
                typeof(double),
                typeof(ColumnFlowPanel),
                new FrameworkPropertyMetadata(
                    double.NaN,
                    FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange
                    ),
                value =>
                {
                    double height = (double)value;
                    return double.IsNaN(height) ||
                          (!double.IsInfinity(height) && height > 0);
                }
                );


        protected override Size MeasureOverride(Size availableSize)
        {
            int count = InternalChildren.Count;
            if (count == 0) return new Size(0, 0);

            int columns = ResolveColumns(availableSize.Width, count);
            int rows = (count + columns - 1) / columns;

            bool isWidthInfinite = double.IsInfinity(availableSize.Width);

            double itemWidth = isWidthInfinite
                ? double.PositiveInfinity
                : Math.Max(0, (availableSize.Width - (columns - 1) * HorizontalSpacing) / columns);

            double fixedHeight = ItemHeight;
            bool hasFixedHeight = !double.IsNaN(fixedHeight);

            Size constraint = new(
                itemWidth,
                hasFixedHeight ? fixedHeight : double.PositiveInfinity
                );

            double maxDesiredHeight = 0;
            double maxDesiredWidth = 0;

            foreach (UIElement child in InternalChildren)
            {
                child.Measure(constraint);

                maxDesiredWidth = Math.Max(maxDesiredWidth, child.DesiredSize.Width);
                maxDesiredHeight = Math.Max(maxDesiredHeight, child.DesiredSize.Height);
            }

            double rowHeight = hasFixedHeight ? fixedHeight : maxDesiredHeight;
            double desiredWidth = isWidthInfinite
                ? maxDesiredWidth * columns + (columns - 1) * HorizontalSpacing
                : availableSize.Width;

            double desiredHeight = rowHeight * rows + (rows - 1) * VerticalSpacing;

            return new Size(desiredWidth, desiredHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int count = InternalChildren.Count;

            if (count == 0) return finalSize;

            int columns = ResolveColumns(finalSize.Width, count);
            int rows = (count + columns - 1) / columns;

            double itemWidth = Math.Max(0, (finalSize.Width - (columns - 1) * HorizontalSpacing) / columns);

            double itemHeight = !double.IsNaN(ItemHeight)
                ? ItemHeight
                : Math.Max(0, (finalSize.Height - (rows - 1) * VerticalSpacing) / rows);

            for (int index = 0; index < count; index++)
            {
                // columns top to bottom, left to right
                int row = index % rows;
                int column = index / rows;

                double x = column * (itemWidth + HorizontalSpacing);
                double y = row * (itemHeight + VerticalSpacing);

                InternalChildren[index].Arrange(new Rect(x, y, itemWidth, itemHeight));
            }

            return finalSize;
        }

        private int ResolveColumns(double width, int childCount)
        {
            if (Columns > 0)
                return Columns;

            int columns = 1;
            if (!double.IsInfinity(width) && width > 0 && MinColumnWidth > 0)
            {
                columns = Math.Max(1, (int)((width + HorizontalSpacing) / (MinColumnWidth + HorizontalSpacing)));
            }

            if (MaxColumns > 0)
                columns = Math.Min(columns, MaxColumns);

            if (childCount <= MinItemsForMultipleColumns)
                columns = 1;

            return Math.Clamp(columns, 1, Math.Max(1, childCount));
        }
    }
}
