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
            if (value is not IEnumerable<Thumbnail> thumbnails)
                return null;

            var list = thumbnails
                .Where(t => !string.IsNullOrWhiteSpace(t.Url))
                .OrderBy(t => (long)t.Width * t.Height)
                .ToList();

            if (list.Count == 0)
                return null;

            if (!TryParseSize(parameter, out int targetWidth, out int targetHeight))
                return list[list.Count / 2].Url;

            return list
                .OrderBy(t => Math.Abs(t.Width - targetWidth) + Math.Abs(t.Height - targetHeight))
                .ThenByDescending(t => (long)t.Width * t.Height)
                .First().Url;
        }

        public object? ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }

        private static bool TryParseSize(object sizeQuery, out int width, out int height)
        {
            width = height = 0;

            string? s = sizeQuery?.ToString()?.Trim();
            if (string.IsNullOrEmpty(s))
                return false;

            string[] parts = s.Split(':');

            if (parts.Length == 1
                && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
                && n > 0)
            {
                width = height = n;
                return true;
            }

            if (parts.Length == 2
                && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) && w > 0
                && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) && h > 0)
            {
                width = w;
                height = h;
                return true;
            }

            return false; // nunca lanzar en un Converter: cae al default
        }
    }
}
