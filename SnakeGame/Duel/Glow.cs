namespace SnakeGame;

/// <summary>
/// The background of the duel screen: green light from the two top corners, fading downwards.
/// It is drawn in half blocks, two square pixels to a cell.
/// </summary>
/// <param name="width">The columns the light spreads over.</param>
/// <param name="height">The rows the light spreads over.</param>
internal sealed class Glow(int width, int height)
{
    private const string Left = "12a150"; // emerald
    private const string Right = "6fae12"; // lime

    /// <summary>The color of a pixel, as hex. There are two pixel rows to a console row.</summary>
    internal string Pixel(int x, int y)
    {
        var half = Math.Max(1, (width - 1) / 2.0);
        var side = Math.Min(1, Math.Abs(x - half) / half); // 0 in the middle, 1 at the edges
        var fade = Math.Max(0, 1 - (y / (height * 1.1)));
        var tint = HalfBlocks.Mix(Left, Right, Math.Clamp(x / (2 * half), 0, 1));
        return HalfBlocks.Mix(Colors.BACKGROUND_GREEN, tint, fade * (0.1 + (0.45 * side)));
    }

    /// <summary>Empty cells of a console row, from the column start up to (not including) end.</summary>
    internal string Space(int row, int start, int end) => end > start ? HalfBlocks.Row(Pixel, row, start, end) : "";

    private static bool IsLine(char c) => c is >= '\u2500' and <= '\u257f';

    /// <summary>A text written on the background, starting at this cell.</summary>
    internal string Text(int column, int row, string text, string color)
    {
        var result = new System.Text.StringBuilder();
        for (var at = 0; at < text.Length;)
        {
            var space = text[at] == ' ';
            var end = at;
            while (end < text.Length && (text[end] == ' ') == space && !IsLine(text[at]))
            {
                end++;
            }
            end = Math.Max(end, at + 1);
            // A word has one background, that of its middle. A frame is long, so each of its cells has its own.
            result.Append(space
                ? Space(row, column + at, column + end)
                : text[at..end].Pastel(color).PastelBg(Pixel(column + ((at + end) / 2), (row * 2) + 1)));
            at = end;
        }
        return result.ToString();
    }
}
