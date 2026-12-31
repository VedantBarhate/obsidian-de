using System.Globalization;

namespace Obsidian.Desktop.Core;

internal static class AccentColor
{
    internal static bool TryParse(string? value, out int rgb)
    {
        rgb = 0;
        var text = value.AsSpan().Trim();
        if (text.StartsWith("#")) text = text[1..];
        return text.Length == 6 && int.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb);
    }

    internal static string Format(int rgb) => $"#{rgb:X6}";

    internal static int ReadableOnDark(int rgb, int background)
    {
        const double minimumContrast = 4.5;
        double backgroundLuminance = Luminance(background);
        if ((Luminance(rgb) + 0.05) / (backgroundLuminance + 0.05) >= minimumContrast) return rgb;

        // Mix with white only as far as needed to keep the chosen hue visible on the shell surfaces.
        int low = 0;
        int high = 255;
        while (low < high)
        {
            int amount = (low + high) / 2;
            if ((Luminance(Lighten(rgb, amount)) + 0.05) / (backgroundLuminance + 0.05) >= minimumContrast)
                high = amount;
            else low = amount + 1;
        }
        return Lighten(rgb, low);
    }

    private static int Lighten(int rgb, int amount)
    {
        int Mix(int channel) => channel + (255 - channel) * amount / 255;
        return (Mix(rgb >> 16) << 16) | (Mix((rgb >> 8) & 255) << 8) | Mix(rgb & 255);
    }

    private static double Luminance(int rgb)
    {
        static double Linear(int channel)
        {
            double srgb = channel / 255d;
            return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(rgb >> 16) + 0.7152 * Linear((rgb >> 8) & 255) + 0.0722 * Linear(rgb & 255);
    }
}
