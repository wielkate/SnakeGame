using System.Linq;
using Figgle;

namespace SnakeGame
{
    /// <summary>Banner text made with Figgle.</summary>
    internal static class AsciiArt
    {
        /// <summary>Renders the text as lines without blank lines, trailing spaces or a shared left indent.</summary>
        internal static string[] Render(string text)
        {
            var lines = FiggleFonts.Colossal.Render(text)
                .Split('\n')
                .Select(line => line.TrimEnd())
                .Where(line => line.Length > 0)
                .ToArray();
            var indent = lines.Min(line => line.Length - line.TrimStart().Length);
            var width = lines.Max(line => line.Length);
            return lines.Select(line => line.Substring(indent).PadRight(width - indent))
            .Prepend("")
            .Append("")
            .ToArray();
        }
    }
}
