using System.Globalization;

namespace DualDsense.Core.Settings;

public readonly record struct Rgb(byte R, byte G, byte B)
{
    public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";
}

public static class ColorUtil
{
    public static bool TryParseHex(string? text, out Rgb color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string hex = text.Trim().TrimStart('#');
        if (hex.Length == 3)
        {
            hex = string.Concat(hex[0], hex[0], hex[1], hex[1], hex[2], hex[2]);
        }

        if (hex.Length != 6 || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
        {
            return false;
        }

        color = new Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    public static Rgb ParseHexOrDefault(string? text, Rgb fallback) => TryParseHex(text, out var c) ? c : fallback;

    /// <summary>Cor da bateria: verde cheia, amarela no meio, vermelha vazia.</summary>
    public static Rgb BatteryColor(int percent)
    {
        double t = Math.Clamp(percent, 0, 100) / 100.0;
        byte r = (byte)Math.Round(t < 0.5 ? 255 : 255 * (1 - t) * 2);
        byte g = (byte)Math.Round(t > 0.5 ? 255 : 255 * t * 2);
        return new Rgb(r, g, 0);
    }
}
