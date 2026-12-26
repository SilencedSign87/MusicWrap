using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows.Data;
using YouTubeMusicAPI.Models;

namespace MusicWrap.UI.Converters
{
    public class FirstThumbnailConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is IEnumerable<Thumbnail> thumbnails)
            {
                return thumbnails
                    .OrderByDescending(t => t.Width * t.Height)
                    .FirstOrDefault()?.Url;
            }
            return null;
        }

        public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
