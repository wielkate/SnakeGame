namespace SnakeGame;

/// <summary>"GAME OVER" in half-block pixels, covering the board of a snake that failed.</summary>
internal static class GameOverArt
{
    private const string Back = "121c54";
    private const string Shadow = "000000";

    // From the top of each word to its middle, and back again
    private static readonly string[] Fire = { "d70000", "e32500", "f04a00", "fc6f00", "ff9300", "ffb600", "ffd900" };

    // '#' is a letter, 'x' its shadow. The second word starts on row 16.
    private static readonly string[] Pixels =
    {
        "...########....######....###....###..##########.",
        "..#########x..########...###x...###x.##########x",
        ".##########x.##########..####..####x.##########x",
        ".###xxxxxxxx.###xxxx###x.####x.####x.###xxxxxxxx",
        ".###x........###x...###x.##########x.###x.......",
        ".###x........###x...###x.##########x.###x.......",
        ".###x........###x...###x.##########x.########...",
        ".###x.#####..##########x.###x##x###x.########x..",
        ".###x.#####x.##########x.###x##x###x.########x..",
        ".###x.#####x.##########x.###x.xx###x.###xxxxxx..",
        ".###x..x###x.###xxxx###x.###x...###x.###x.......",
        ".##########x.###x...###x.###x...###x.##########.",
        "..#########x.###x...###x.###x...###x.##########x",
        "...########x.###x...###x.###x...###x.##########x",
        "....xxxxxxxx..xxx....xxx..xxx....xxx..xxxxxxxxxx",
        "................................................",
        "...######....###....###..##########..########...",
        "..########...###x...###x.##########x.##########.",
        ".##########..###x...###x.##########x.##########x",
        ".###xxxx###x.###x...###x.###xxxxxxxx.###xxxx###x",
        ".###x...###x.###x...###x.###x........###x...###x",
        ".###x...###x.###x...###x.###x........###x...###x",
        ".###x...###x.###x...###x.########....##########x",
        ".###x...###x.###x...###x.########x...########xxx",
        ".###x...###x.####..####x.########x...########x..",
        ".###x...###x..###x.###xx.###xxxxxx...###x####x..",
        ".###x...###x..########x..###x........###x######.",
        ".##########x...######xx..##########..###x.x####x",
        "..########xx....####xx...##########x.###x..####x",
        "...######xx.....####x....##########x.###x..####x",
        "....xxxxxx.......xxxx.....xxxxxxxxxx..xxx...xxxx",
    };

    /// <summary>The console rows that cover a board of this many columns and rows.</summary>
    internal static string[] Cover(int columns, int rows)
    {
        // Too small for the letters: the same colors with the words as text
        if (columns < Pixels[0].Length || rows * 2 < Pixels.Length + 2)
        {
            return Enumerable.Range(0, rows)
                .Select(y => (y == rows / 2 ? new string(' ', (columns - 9) / 2) + "GAME OVER" : "").PadRight(columns)
                    .Pastel(Fire[^1]).PastelBg(Back))
                .ToArray();
        }

        var left = (columns - Pixels[0].Length) / 2;
        var top = Math.Max(2, ((rows * 2) - Pixels.Length) / 2); // two pixel rows are the free line above
        return Enumerable.Range(0, rows)
            .Select(row => HalfBlocks.Row((x, y) => Color(x - left, y - top), row, 0, columns))
            .ToArray();
    }

    private static string Color(int x, int y)
    {
        if (y < 0 || y >= Pixels.Length || x < 0 || x >= Pixels[0].Length || Pixels[y][x] == '.')
        {
            return Back;
        }
        if (Pixels[y][x] == 'x')
        {
            return Shadow;
        }
        var line = y % 16; // 0..13 inside a word
        return Fire[Math.Min(line, 13 - line)];
    }
}
