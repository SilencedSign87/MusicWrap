using System.Globalization;
using System.Windows.Data;
using MusicWrap.Data.Helpers;

namespace MusicWrap.UI.Converters
{
    public class SecondsToDisplayTime : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not IConvertible || value is string)
                return "0 seconds";

            double seconds;

            try
            {
                seconds = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
            }
            catch (Exception)
            {
                return "0 seconds";
            }

            if (seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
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
