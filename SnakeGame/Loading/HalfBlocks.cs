#nullable disable
using System;
using System.Text;

namespace SnakeGame
{
    /// <summary>Pixel pictures made of half blocks: two pixels, one above the other, share one console cell.</summary>
    internal static class HalfBlocks
    {
        /// <summary>
        /// One console row of a picture, from the column start up to (not including) end.
        /// colorAt gives the color of a pixel as hex, and the row covers the pixel rows 2 * row and 2 * row + 1.
        /// </summary>
        internal static string Row(Func<int, int, string> colorAt, int row, int start, int end)
        {
            var text = new StringBuilder();
            var run = new StringBuilder();
            string runFront = null;
            string runBack = null;

            for (var x = start; x < end; x++)
            {
                var upper = colorAt(x, row * 2);
                var lower = colorAt(x, (row * 2) + 1);

                // Neighbours with the same two colors are written together
                if (run.Length > 0 && (upper != runFront || lower != runBack))
                {
                    text.Append(run.ToString().Pastel(runFront).PastelBg(runBack));
                    run.Clear();
                }
                runFront = upper;
                runBack = lower;
                run.Append(upper == lower ? ' ' : '▀');
            }

            if (run.Length > 0)
            {
                text.Append(run.ToString().Pastel(runFront).PastelBg(runBack));
            }
            return text.ToString();
        }

        /// <summary>A color between two hex colors, as hex.</summary>
        internal static string Mix(string first, string second, double amount)
        {
            var a = Convert.ToInt32(first, 16);
            var b = Convert.ToInt32(second, 16);
            return $"{Channel(a, b, 16, amount):x2}{Channel(a, b, 8, amount):x2}{Channel(a, b, 0, amount):x2}";
        }

        private static int Channel(int a, int b, int shift, double amount)
        {
            var low = (a >> shift) & 0xff;
            var high = (b >> shift) & 0xff;
            return (int)Math.Round(low + ((high - low) * amount));
        }
    }
}
