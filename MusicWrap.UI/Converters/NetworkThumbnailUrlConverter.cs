using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Data;

namespace MusicWrap.UI.Converters
{
    public class NetworkThumbnailUrlConverter : IValueConverter
    {
        private static readonly Regex SizeToken = new(@"([=-])(?:w\d+-h\d+|s\d+)(?=[-=]|$)", RegexOptions.Compiled);
        public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string url || string.IsNullOrWhiteSpace(url))
                return null;

            var size = ParseSize(parameter);
            if (size <= 0)
                return url;

            var absolute = url.StartsWith("//", StringComparison.Ordinal) ? "https:" + url : url;
            if (!SizeToken.IsMatch(absolute))
                return absolute;

            return SizeToken.Replace(absolute, m => $"{m.Groups[1].Value}w{size}-h{size}", 1);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

        private static int ParseSize(object? parameter) => parameter switch
        {
            int i when i > 0 => i,
            string s when int.TryParse(s, out var parsed) && parsed > 0 => parsed,
            _ => 0,
        };
    }
}
