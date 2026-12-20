using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media;

namespace MusicWrap.UI.Helpers
{
    public static class ColorHelper
    {
        /// <summary>
        /// Converts HSL values to a Color object.
        /// </summary>
        /// <param name="hue"> The hue value (0-360) </param>
        /// <param name="saturation"> The saturation value (0-1) </param>
        /// <param name="lightness"> The lightness value (0-1) </param>
        /// <param name="alpha"> The alpha value (0-255) </param>
        /// <returns></returns>
        public static Color FromHSL(double hue, double saturation, double lightness, byte alpha = 255)
        {
            hue = (hue % 360 + 360) % 360;
            saturation = Math.Clamp(saturation, 0.0, 1.0);
            lightness = Math.Clamp(lightness, 0.0, 1.0);

            double c = (1.0 - Math.Abs(2.0 * lightness - 1.0)) * saturation;
            double x = c * (1.0 - Math.Abs((hue / 60.0) % 2.0 - 1.0));
            double m = lightness - c / 2.0;

            double r1 = 0, g1 = 0, b1 = 0;

            if (hue < 60) { r1 = c; g1 = x; b1 = 0; }
            else if (hue < 120) { r1 = x; g1 = c; b1 = 0; }
            else if (hue < 180) { r1 = 0; g1 = c; b1 = x; }
            else if (hue < 240) { r1 = 0; g1 = x; b1 = c; }
            else if (hue < 300) { r1 = x; g1 = 0; b1 = c; }
            else { r1 = c; g1 = 0; b1 = x; }

            byte r = (byte)Math.Round((r1 + m) * 255.0);
            byte g = (byte)Math.Round((g1 + m) * 255.0);
            byte b = (byte)Math.Round((b1 + m) * 255.0);

            return Color.FromArgb(alpha, r, g, b);
        }
    }
}
