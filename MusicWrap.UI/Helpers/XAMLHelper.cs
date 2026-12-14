using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;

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
    }
}
