using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace MusicWrap.UI.Helpers
{
    public class IconExtension : MarkupExtension
    {
        public string Glyph { get; set; } = "e80f";
        public double FontSize { get; set; } = 14;
        public string FontFamily { get; set; } = "Segoe Fluent Icons";

        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            if (!string.IsNullOrEmpty(Glyph))
            {
                return new TextBlock
                {
                    Text = ConvertHexToChar(Glyph),
                    FontSize = FontSize,
                    FontFamily = new System.Windows.Media.FontFamily(FontFamily),
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
            }
            return DependencyProperty.UnsetValue;
        }

        public static Regex HexRegex { get; } = new Regex(@"^(?:\\x)?([0-9a-fA-F]{4,6})$", RegexOptions.Compiled);
        public static string ConvertHexToChar(string hex)
        {
            if (HexRegex.IsMatch(hex))
            {
                int code = int.Parse(HexRegex.Match(hex).Groups[1].Value, System.Globalization.NumberStyles.HexNumber);
                return char.ConvertFromUtf32(code);
            }
            return hex; // Return the original string if it's not a valid hex
        }
    }
}
