namespace SnakeGame;

/// <summary>Big letters and digits for the title and the score, drawn with block characters: six columns wide, seven rows tall.</summary>
internal static class AsciiArt
{
    internal const int GlyphWidth = 6;
    internal const int GlyphHeight = 7;

    private static readonly Dictionary<char, string[]> Glyphs = new()
    {
        ['0'] = new[] { " ████ ", "██  ██", "██  ██", "██  ██", "██  ██", "██  ██", " ████ " },
        ['1'] = new[] { "  ██  ", " ███  ", "  ██  ", "  ██  ", "  ██  ", "  ██  ", "██████" },
        ['2'] = new[] { " ████ ", "██  ██", "    ██", "  ███ ", " ██   ", "██    ", "██████" },
        ['3'] = new[] { "█████ ", "    ██", "    ██", " ████ ", "    ██", "    ██", "█████ " },
        ['4'] = new[] { "██  ██", "██  ██", "██  ██", "██████", "    ██", "    ██", "    ██" },
        ['5'] = new[] { "██████", "██    ", "█████ ", "    ██", "    ██", "██  ██", " ████ " },
        ['6'] = new[] { " ████ ", "██    ", "██    ", "█████ ", "██  ██", "██  ██", " ████ " },
        ['7'] = new[] { "██████", "    ██", "   ██ ", "  ██  ", "  ██  ", "  ██  ", "  ██  " },
        ['8'] = new[] { " ████ ", "██  ██", "██  ██", " ████ ", "██  ██", "██  ██", " ████ " },
        ['9'] = new[] { " ████ ", "██  ██", "██  ██", " █████", "    ██", "    ██", " ████ " },
        ['S'] = new[] { " █████", "██    ", "██    ", " ████ ", "    ██", "    ██", "█████ " },
        ['N'] = new[] { "██  ██", "███ ██", "██████", "██ ███", "██  ██", "██  ██", "██  ██" },
        ['A'] = new[] { " ████ ", "██  ██", "██  ██", "██████", "██  ██", "██  ██", "██  ██" },
        ['K'] = new[] { "██  ██", "██ ██ ", "████  ", "███   ", "████  ", "██ ██ ", "██  ██" },
        ['E'] = new[] { "██████", "██    ", "██    ", "█████ ", "██    ", "██    ", "██████" },
    };

    /// <summary>
    /// Draws the text in big blocks, as <see cref="GlyphHeight"/> rows of the same length. What the font does not have
    /// becomes a blank. <paramref name="padded"/> adds a blank row above and below, which the title likes and the score does not.
    /// </summary>
    internal static string[] Render(string text, int gap = 1, bool padded = true)
    {
        var rows = new string[GlyphHeight];
        for (var row = 0; row < GlyphHeight; row++)
        {
            rows[row] = string.Join(new string(' ', gap), text.ToUpperInvariant().Select(ch =>
                Glyphs.TryGetValue(ch, out var glyph) ? glyph[row] : new string(' ', GlyphWidth)));
        }
        return padded ? rows.Prepend("").Append("").ToArray() : rows;
    }
}
