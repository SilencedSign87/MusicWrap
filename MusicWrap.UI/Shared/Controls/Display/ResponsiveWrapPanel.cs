using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Controls
{
    public class ResponsiveWrapPanel : Panel
    {
        public static readonly DependencyProperty HorizontalSpacingProperty =
    DependencyProperty.Register(
        nameof(HorizontalSpacing),
        typeof(double),
        typeof(ResponsiveWrapPanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double HorizontalSpacing
        {
            get => (double)GetValue(HorizontalSpacingProperty);
            set => SetValue(HorizontalSpacingProperty, value);
        }

        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(
                nameof(VerticalSpacing),
                typeof(double),
                typeof(ResponsiveWrapPanel),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double VerticalSpacing
        {
            get => (double)GetValue(VerticalSpacingProperty);
            set => SetValue(VerticalSpacingProperty, value);
        }

        public static readonly DependencyProperty MinItemWidthProperty =
        DependencyProperty.Register(
           nameof(MinItemWidth),
           typeof(double),
           typeof(ResponsiveWrapPanel),
           new FrameworkPropertyMetadata(150.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public double MinItemWidth
        {
            get => (double)GetValue(MinItemWidthProperty);
            set => SetValue(MinItemWidthProperty, value);
        }

        public static readonly DependencyProperty StretchLastRowProperty =
            DependencyProperty.Register(
                nameof(StretchLastRow),
                typeof(bool),
                typeof(ResponsiveWrapPanel),
                new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure));

        public bool StretchLastRow
        {
            get => (bool)GetValue(StretchLastRowProperty);
            set => SetValue(StretchLastRowProperty, value);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            int totalItems = InternalChildren.Count;
            if (totalItems == 0)
                return new Size();

            double panelWidth = double.IsInfinity(availableSize.Width)
                ? 0
                : availableSize.Width;

            int columns = panelWidth > 0
                ? Math.Max(1, (int)((panelWidth + HorizontalSpacing) /
                                   (MinItemWidth + HorizontalSpacing)))
                : totalItems;

            double totalHeight = 0;
            int index = 0;

            while (index < totalItems)
            {
                int itemsInRow = Math.Min(columns, totalItems - index);

                bool isIncompleteLastRow =
                    (index + itemsInRow == totalItems) &&
                    (itemsInRow < columns);

                double currentItemWidth;

                if (panelWidth > 0)
                {
                    double availableRowWidth = panelWidth -
                        (itemsInRow - 1) * HorizontalSpacing;

                    currentItemWidth =
                        (StretchLastRow && isIncompleteLastRow)
                        ? availableRowWidth / itemsInRow
                        : (panelWidth -
                           (columns - 1) * HorizontalSpacing) / columns;
                }
                else
                {
                    currentItemWidth = MinItemWidth;
                }

                double currentRowHeight = 0;

                for (int i = 0; i < itemsInRow; i++)
                {
                    UIElement child = InternalChildren[index + i];

                    child.Measure(new Size(
                        currentItemWidth,
                        availableSize.Height));

                    currentRowHeight = Math.Max(
                        currentRowHeight,
                        child.DesiredSize.Height);
                }

                totalHeight += currentRowHeight;

                if (index + itemsInRow < totalItems)
                    totalHeight += VerticalSpacing;

                index += itemsInRow;
            }

            double desiredWidth = panelWidth > 0
                ? panelWidth
                : columns * MinItemWidth +
                  (columns - 1) * HorizontalSpacing;

            return new Size(desiredWidth, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int totalItems = InternalChildren.Count;

            if (totalItems == 0)
                return finalSize;

            int columns = Math.Max(
                1,
                (int)((finalSize.Width + HorizontalSpacing) /
                      (MinItemWidth + HorizontalSpacing)));

            double baseItemWidth =
                (finalSize.Width -
                 (columns - 1) * HorizontalSpacing) / columns;

            double y = 0;
            int index = 0;

            while (index < totalItems)
            {
                int itemsInRow = Math.Min(columns, totalItems - index);

                bool isIncompleteLastRow =
                    (index + itemsInRow == totalItems) &&
                    (itemsInRow < columns);

                double currentItemWidth;

                if (StretchLastRow && isIncompleteLastRow)
                {
                    currentItemWidth =
                        (finalSize.Width -
                         (itemsInRow - 1) * HorizontalSpacing) / itemsInRow;
                }
                else
                {
                    currentItemWidth = baseItemWidth;
                }

                double rowHeight = 0;

                for (int i = 0; i < itemsInRow; i++)
                {
                    rowHeight = Math.Max(
                        rowHeight,
                        InternalChildren[index + i].DesiredSize.Height);
                }

                for (int i = 0; i < itemsInRow; i++)
                {
                    double x = i * (currentItemWidth + HorizontalSpacing);

                    InternalChildren[index + i].Arrange(
                        new Rect(
                            x,
                            y,
                            currentItemWidth,
                            rowHeight));
                }

                y += rowHeight + VerticalSpacing;
                index += itemsInRow;
            }

            return finalSize;
        }

    }
}
