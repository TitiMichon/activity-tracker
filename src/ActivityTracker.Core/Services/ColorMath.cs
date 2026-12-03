using System.Globalization;

namespace ActivityTracker.Core.Services;

/// <summary>A color as hue (0-360°), saturation and lightness (0-1): what the color wheel edits.</summary>
public readonly record struct Hsl(double Hue, double Saturation, double Lightness);

/// <summary>
/// Hex ↔ HSL for the color wheel (#110): its disc picks the hue (angle, 0° at the top, clockwise) and the saturation
/// (distance from the center), its bar the lightness from black (0) through the pure color (0.5) to white (1).
/// </summary>
public static class ColorMath
{
    /// <summary>The <c>#rrggbb</c> (lower case) of <paramref name="color"/>.</summary>
    public static string ToHex(Hsl color)
    {
        var h = ((color.Hue % 360) + 360) % 360;
        var s = Math.Clamp(color.Saturation, 0, 1);
        var l = Math.Clamp(color.Lightness, 0, 1);
        var c = (1 - Math.Abs((2 * l) - 1)) * s;
        var x = c * (1 - Math.Abs((h / 60 % 2) - 1));
        var m = l - (c / 2);
        var (r, g, b) = (int)(h / 60) switch
        {
            0 => (c, x, 0d),
            1 => (x, c, 0d),
            2 => (0d, c, x),
            3 => (0d, x, c),
            4 => (x, 0d, c),
            _ => (c, 0d, x),
        };

        return $"#{Byte(r + m):x2}{Byte(g + m):x2}{Byte(b + m):x2}";
    }

    /// <summary>The HSL of a <c>#rrggbb</c> (or <c>#rgb</c>) color; a gray when it is not one.</summary>
    public static Hsl FromHex(string? hex)
    {
        if (!EntryAppearance.IsHexColor(hex))
        {
            return new(0, 0, 0.5);
        }

        if (hex!.Length == 4)
        {
            hex = $"#{hex[1]}{hex[1]}{hex[2]}{hex[2]}{hex[3]}{hex[3]}";
        }

        double Channel(int i) => int.Parse(hex.AsSpan(1 + (2 * i), 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
        var (r, g, b) = (Channel(0), Channel(1), Channel(2));
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var l = (max + min) / 2;
        var d = max - min;
        if (d == 0)
        {
            return new(0, 0, l);
        }

        var s = d / (1 - Math.Abs((2 * l) - 1));
        var h = max == r ? 60 * (((g - b) / d) % 6)
            : max == g ? 60 * (((b - r) / d) + 2)
            : 60 * (((r - g) / d) + 4);
        return new((h + 360) % 360, Math.Min(s, 1), l);
    }

    /// <summary>
    /// <paramref name="from"/> moved toward <paramref name="to"/> by <paramref name="amount"/> (0: from, 1: to), in RGB,
    /// as <c>#rrggbb</c>. A color that is not one counts as gray.
    /// </summary>
    public static string Mix(string from, string to, double amount)
    {
        var (a, b) = (Rgb(from), Rgb(to));
        var t = Math.Clamp(amount, 0, 1);
        double Channel(int i) => (a[i] + ((b[i] - a[i]) * t)) / 255d;
        return $"#{Byte(Channel(0)):x2}{Byte(Channel(1)):x2}{Byte(Channel(2)):x2}";
    }

    private static int[] Rgb(string hex)
    {
        var full = ToHex(FromHex(hex)); // normalizes #rgb and invalid values
        return [.. Enumerable.Range(0, 3).Select(i => int.Parse(full.AsSpan(1 + (2 * i), 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture))];
    }

    private static int Byte(double channel) => (int)Math.Round(Math.Clamp(channel, 0, 1) * 255);
}
