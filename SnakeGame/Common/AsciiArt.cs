using Figgle;

namespace SnakeGame;

/// <summary>Banner text made with Figgle: the title and the score.</summary>
internal static class AsciiArt
{
    /// <summary>Renders the text as lines without trailing spaces or a shared left indent, with a blank line above and below.</summary>
    internal static string[] Render(string text)
    {
        var lines = FiggleFonts.Colossal.Render(text)
            .Split('\n')
            .Select(line => line.TrimEnd())
            .Where(line => line.Length > 0)
            .ToArray();
        var indent = lines.Min(line => line.Length - line.TrimStart().Length);
        var width = lines.Max(line => line.Length);
        return lines.Select(line => line[indent..].PadRight(width - indent))
            .Prepend("")
            .Append("")
            .ToArray();
    }

    /// <summary>Which of <paramref name="colors"/> a row of art gets, so the colors run from the first row to the last.</summary>
    internal static int GradientIndex(int row, int rows, int colors) =>
        rows <= 1 ? 0 : Math.Clamp(row * (colors - 1) / (rows - 1), 0, colors - 1);
}
