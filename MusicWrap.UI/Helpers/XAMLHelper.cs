using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace MusicWrap.UI.Helpers
{
    public static class XAMLHelper
    {
        public static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current is not null)
            {
                if (current is T result)
                    return result;

                current = System.Windows.Media.VisualTreeHelper
                    .GetParent(current);
            }

            return null;
        }

        public static Binding CreateBinding(string path, object source, BindingMode mode = BindingMode.Default)
        {
            return new Binding(path)
            {
                Source = source,
                Mode = mode
            };
        }

        public static void SetBinding(DependencyObject target, DependencyProperty property, string path, object source, BindingMode mode = BindingMode.Default)
        {
            var binding = CreateBinding(path, source, mode);
            BindingOperations.SetBinding(target, property, binding);
        }
        public static TextBlock CreateGlyphIcon(string hexGlyph, double fontSize = 16)
        {
            var textBlock = new TextBlock
            {
                Text = IconExtension.ConvertHexToChar(hexGlyph),
                FontSize = fontSize,
                FontFamily = new System.Windows.Media.FontFamily("Segoe Fluent Icons"),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            return textBlock;
        }
        public static BitmapImage CreateImageFromResources(string ResourcePath)
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri($"pack://application:,,,/Resources/{ResourcePath}");
            bitmap.EndInit();
            return bitmap;
        }
    }
}
