namespace SnakeGame;

/// <summary>Big digits for the score, drawn with block characters.</summary>
internal static class AsciiArt
{
    private static readonly string[][] Digits =
    {
        new[] { "█▀▀█", "█  █", "█▄▄█" },
        new[] { " ▄█ ", "  █ ", " ▄█▄" },
        new[] { "▀▀▀█", "▄▀▀ ", "█▄▄▄" },
        new[] { "▀▀▀█", " ▀▀█", "▄▄▄█" },
        new[] { "█  █", "█▄▄█", "   █" },
        new[] { "█▀▀▀", "▀▀▀█", "▄▄▄█" },
        new[] { "█▀▀▀", "█▀▀█", "█▄▄█" },
        new[] { "▀▀▀█", "  █▀", " █  " },
        new[] { "█▀▀█", "█▀▀█", "█▄▄█" },
        new[] { "█▀▀█", "▀▀▀█", "▄▄▄█" },
    };

    /// <summary>Renders a number as three rows of block characters, one blank row above and below.</summary>
    internal static string[] Render(string number)
    {
        var rows = new string[3];
        for (var row = 0; row < 3; row++)
        {
            rows[row] = string.Join(" ", number.Where(char.IsAsciiDigit).Select(digit => Digits[digit - '0'][row]));
        }
        return rows.Prepend("").Append("").ToArray();
    }
}
