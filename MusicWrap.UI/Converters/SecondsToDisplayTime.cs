using MusicWrap.Data.Helpers;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows.Data;

namespace MusicWrap.UI.Converters
{
    public class SecondsToDisplayTime : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not long seconds || seconds <= 0)
                return "0 seconds";

            var timespan = TimeSpan.FromSeconds(seconds);

            return FormatHelpers.FormatRelativeTime(timespan);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
