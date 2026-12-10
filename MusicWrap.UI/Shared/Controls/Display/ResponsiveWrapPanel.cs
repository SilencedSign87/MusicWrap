using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace MusicWrap.UI.Controls
{
    public class ResponsiveWrapPanel : Panel
    {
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
            if (totalItems == 0) return new Size();

            double panelWidth = double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width;
            int columns = panelWidth > 0 ? Math.Max(1, (int)(panelWidth / MinItemWidth)) : totalItems;
            double baseItemWidth = panelWidth > 0 ? panelWidth / columns : MinItemWidth;

            double totalHeight = 0;
            int index = 0;

            while (index < totalItems)
            {
                int itemsInRow = Math.Min(columns, totalItems - index);
                bool isIncompleteLastRow = (index + itemsInRow == totalItems) && (itemsInRow < columns);

                // Calcula el ancho real para medir correctamente textos con salto de línea
                double currentItemWidth = (panelWidth > 0 && StretchLastRow && isIncompleteLastRow)
                    ? panelWidth / itemsInRow
                    : baseItemWidth;

                double currentRowHeight = 0;

                for (int i = 0; i < itemsInRow; i++)
                {
                    UIElement child = InternalChildren[index + i];
                    child.Measure(new Size(currentItemWidth, availableSize.Height));
                    currentRowHeight = Math.Max(currentRowHeight, child.DesiredSize.Height);
                }

                totalHeight += currentRowHeight;
                index += itemsInRow;
            }

            return new Size(panelWidth > 0 ? panelWidth : columns * MinItemWidth, totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            int totalItems = InternalChildren.Count;
            if (totalItems == 0) return finalSize;

            int columns = Math.Max(1, (int)(finalSize.Width / MinItemWidth));
            double baseItemWidth = finalSize.Width / columns;

            double y = 0;
            int index = 0;

            while (index < totalItems)
            {
                int itemsInRow = Math.Min(columns, totalItems - index);
                bool isIncompleteLastRow = (index + itemsInRow == totalItems) && (itemsInRow < columns);

                double currentItemWidth = (StretchLastRow && isIncompleteLastRow)
                    ? finalSize.Width / itemsInRow
                    : baseItemWidth;

                double rowHeight = 0;

                for (int i = 0; i < itemsInRow; i++)
                {
                    rowHeight = Math.Max(rowHeight, InternalChildren[index + i].DesiredSize.Height);
                }

                for (int i = 0; i < itemsInRow; i++)
                {
                    InternalChildren[index + i].Arrange(new Rect(i * currentItemWidth, y, currentItemWidth, rowHeight));
                }

                y += rowHeight;
                index += itemsInRow;
            }

            return finalSize;
        }
    }
}
