using System.Globalization;

namespace SnakeGame;

/// <summary>24-bit terminal colors as plain escape codes, so no package is needed. Hex values look like "5a9063".</summary>
internal static class Ansi
{
    internal const string Reset = "\u001b[0m";

    internal static string Pastel(this string text, string hex) => $"\u001b[38;2;{Rgb(hex)}m{text}{Reset}";

    // Keeps the background after an inner Reset, so a foreground color can sit on top of it
    internal static string PastelBg(this string text, string hex)
    {
        var start = $"\u001b[48;2;{Rgb(hex)}m";
        return start + text.Replace(Reset, Reset + start) + Reset;
    }

    internal static string Pastel(this string text, System.Drawing.Color color) => text.Pastel(Hex(color));

    internal static string PastelBg(this string text, System.Drawing.Color color) => text.PastelBg(Hex(color));

    private static string Hex(System.Drawing.Color color) => $"{color.R:x2}{color.G:x2}{color.B:x2}";

    private static string Rgb(string hex)
    {
        var value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return $"{value >> 16 & 0xff};{value >> 8 & 0xff};{value & 0xff}";
    }
}
