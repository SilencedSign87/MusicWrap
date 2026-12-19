using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Data;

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
    }
}
