using System.Globalization;

namespace MapEngine.Core.Services;

public static class ColorScale
{
    public static string NormalizeHex(string value)
    {
        if (!TryParseHex(value, out var red, out var green, out var blue))
        {
            throw new FormatException($"'{value}' is not a valid RGB hex color.");
        }

        return FormatHex(red, green, blue);
    }

    public static bool TryNormalizeHex(string value, out string hex)
    {
        if (TryParseHex(value, out var red, out var green, out var blue))
        {
            hex = FormatHex(red, green, blue);
            return true;
        }

        hex = string.Empty;
        return false;
    }

    public static string Interpolate(string minimumHex, string maximumHex, double t)
    {
        if (!TryParseHex(minimumHex, out var minRed, out var minGreen, out var minBlue))
        {
            throw new FormatException($"'{minimumHex}' is not a valid RGB hex color.");
        }

        if (!TryParseHex(maximumHex, out var maxRed, out var maxGreen, out var maxBlue))
        {
            throw new FormatException($"'{maximumHex}' is not a valid RGB hex color.");
        }

        t = Math.Clamp(t, 0, 1);

        return FormatHex(
            (byte)Math.Round(minRed + ((maxRed - minRed) * t)),
            (byte)Math.Round(minGreen + ((maxGreen - minGreen) * t)),
            (byte)Math.Round(minBlue + ((maxBlue - minBlue) * t)));
    }

    public static string FormatNumber(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static bool TryParseHex(string value, out byte red, out byte green, out byte blue)
    {
        red = 0;
        green = 0;
        blue = 0;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().TrimStart('#');
        if (normalized.Length == 3)
        {
            normalized = string.Concat(normalized.Select(character => $"{character}{character}"));
        }

        if (normalized.Length != 6)
        {
            return false;
        }

        return byte.TryParse(normalized.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out red)
               && byte.TryParse(normalized.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out green)
               && byte.TryParse(normalized.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out blue);
    }

    private static string FormatHex(byte red, byte green, byte blue)
    {
        return $"#{red:X2}{green:X2}{blue:X2}";
    }
}
