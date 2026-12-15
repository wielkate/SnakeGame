using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using Pastel;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>
    /// A shimmering gradient LOADING title above a gradient progress bar with a stage line and a fact,
    /// and a Nokia phone playing Snake beside them when the window is big enough.
    /// </summary>
    internal static class LoadingScreen
    {
        private const string Word = "LOADING";
        private const int GlyphWidth = 5;
        private const int GlyphHeight = 5;
        private const int FrameMilliseconds = 40;
        private const int BlinkFrames = 6;
        private const int BarSuffix = 5; // " 100%"
        private const int PhoneGap = 4;
        private const string TitleStart = "2f5f3a";
        private const string TitleEnd = "8fe39d";

        private static readonly string[] Stages =
        {
            "Warming up the snake",
            "Spawning fruit",
            "Laying obstacles",
            "Tuning speed"
        };

        private static readonly int TitleColumns = Word.Length * (GlyphWidth + 1) - 1;
        private static readonly Color BarStart = Color.FromArgb(47, 95, 58);
        private static readonly Color BarEnd = Color.FromArgb(143, 227, 157);
        private static readonly Color BarLead = Color.FromArgb(227, 255, 232);

        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['L'] = new[] { "X....", "X....", "X....", "X....", "XXXXX" },
            ['O'] = new[] { ".XXX.", "X...X", "X...X", "X...X", ".XXX." },
            ['A'] = new[] { ".XXX.", "X...X", "XXXXX", "X...X", "X...X" },
            ['D'] = new[] { "XXXX.", "X...X", "X...X", "X...X", "XXXX." },
            ['I'] = new[] { "XXXXX", "..X..", "..X..", "..X..", "XXXXX" },
            ['N'] = new[] { "X...X", "XX..X", "X.X.X", "X..XX", "X...X" },
            ['G'] = new[] { ".XXXX", "X....", "X..XX", "X...X", ".XXXX" },
        };

        /// <summary>Runs the loading animation from 0 to 100 percent. The console must already be cleared.</summary>
        internal static void Run(string fact)
        {
            var width = Console.WindowWidth;
            var height = Console.WindowHeight;

            // The phone stands to the right of the text when the window is wide and tall enough for both
            var showPhone = width >= TitleColumns + BarSuffix + PhoneGap + NokiaPhone.Width + 2 && height > NokiaPhone.Rows;
            var reserved = showPhone ? PhoneGap + NokiaPhone.Width : 0;

            var pixelWidth = width >= TitleColumns * 2 + 4 + reserved ? 2 : 1; // a console cell is about twice as tall as wide
            var titleWidth = TitleColumns * pixelWidth;
            var showTitle = titleWidth <= width - reserved;
            var barLength = Math.Max(1, Math.Min(titleWidth, width - reserved - 12));
            var textWidth = Math.Max(titleWidth, barLength + BarSuffix);
            var blockLeft = Math.Max(0, (width - (textWidth + reserved)) / 2);
            var titleLeft = blockLeft + Math.Max(0, (textWidth - titleWidth) / 2);
            var barLeft = blockLeft + Math.Max(0, (textWidth - (barLength + BarSuffix)) / 2);
            var phoneLeft = blockLeft + textWidth + PhoneGap;

            var factWidth = Math.Max(20, Math.Min(width - reserved - 4, barLength + 10));
            var factLines = new[] { "Did you know?" }.Concat(Wrap(fact, factWidth)).ToList();
            var textHeight = GlyphHeight + 2 + 3 + factLines.Count; // title, bar and stage, fact

            // The text is centered next to the phone, or on its own in a small window
            var phoneTop = Math.Max(0, (height - NokiaPhone.Rows) / 2);
            var top = showPhone
                ? phoneTop + Math.Max(0, (NokiaPhone.Rows - textHeight) / 2)
                : Math.Max(0, (height - textHeight) / 2);
            var barRow = top + GlyphHeight + 2;

            var stageWidth = Stages.Max(stage => stage.Length);
            var factRow = barRow + 3;
            foreach (var line in factLines)
            {
                WriteCentered(line, factRow++, GREEN, blockLeft, textWidth, height);
            }

            var phone = showPhone ? new NokiaPhone() : null;
            phone?.Draw(phoneLeft, phoneTop, 0, true);

            for (var percent = 0; percent <= 100; percent++)
            {
                var seconds = percent * FrameMilliseconds / 1000.0;
                var blink = percent / BlinkFrames % 2 == 0;
                if (showTitle)
                {
                    for (var row = 0; row < GlyphHeight; row++)
                    {
                        Console.SetCursorPosition(titleLeft, top + row);
                        Console.Write(TitleRow(row, percent, seconds, pixelWidth));
                    }
                }
                Console.SetCursorPosition(barLeft, barRow);
                Console.Write(Bar(percent, barLength, blink));
                Console.SetCursorPosition(barLeft, barRow + 1);
                Console.Write(Stages[Math.Min(Stages.Length - 1, percent / 25)].PadRight(stageWidth).Pastel(BROWN).PastelBg(BACKGROUND_GREEN));
                phone?.DrawScreen(phoneLeft, phoneTop, percent, blink);
                Thread.Sleep(FrameMilliseconds);
            }
        }

        private static void WriteCentered(string text, int row, string color, int left, int width, int height)
        {
            if (row >= height - 1)
            {
                return;
            }
            Console.SetCursorPosition(left + Math.Max(0, (width - text.Length) / 2), row);
            Console.Write(text.Pastel(color).PastelBg(BACKGROUND_GREEN));
        }

        private static string TitleRow(int row, int percent, double seconds, int pixelWidth)
        {
            var sweep = ((seconds * 0.55) % 1.4) * 52 - 6; // a light that crosses the title from left to right
            var litColumns = percent / 100.0 * TitleColumns;
            var result = new StringBuilder();
            var runColor = (string)null;
            var runLength = 0;

            void Flush()
            {
                if (runLength == 0)
                {
                    return;
                }
                result.Append(runColor == null
                    ? new string(' ', runLength).PastelBg(BACKGROUND_GREEN)
                    : new string('█', runLength).Pastel(runColor).PastelBg(BACKGROUND_GREEN));
                runLength = 0;
            }

            for (var column = 0; column < TitleColumns; column++)
            {
                var indexInGlyph = column % (GlyphWidth + 1);
                var isPixel = indexInGlyph < GlyphWidth && Glyphs[Word[column / (GlyphWidth + 1)]][row][indexInGlyph] == 'X';
                var lit = column < litColumns;
                var distance = Math.Abs(column - sweep);

                string color = null;
                if (isPixel)
                {
                    color = distance < 1.5 ? SHIMMER_BRIGHT
                        : distance < 4 && lit ? SHIMMER_SOFT
                        : lit ? Gradient(column, row)
                        : TITLE_DIM;
                }
                if (color != runColor)
                {
                    Flush();
                    runColor = color;
                }
                runLength += pixelWidth;
            }
            Flush();
            return result.ToString();
        }

        // Dark green on the left to light green on the right, like the bar, and a little lighter on the top rows
        private static string Gradient(int column, int row)
        {
            var color = HalfBlocks.Mix(TitleStart, TitleEnd, column / (double)(TitleColumns - 1));
            return HalfBlocks.Mix(color, "ffffff", (GlyphHeight - 1 - row) * 0.05);
        }

        private static string Bar(int percent, int barLength, bool leadBright)
        {
            var filled = (int)Math.Round(percent * barLength / 100.0);
            var result = new StringBuilder();
            for (var i = 0; i < barLength; i++)
            {
                if (i >= filled)
                {
                    result.Append("▊".Pastel(BAR_EMPTY));
                    continue;
                }
                var position = barLength > 1 ? i / (double)(barLength - 1) : 0;
                var color = i == filled - 1 && leadBright ? BarLead : Mix(BarStart, BarEnd, position);
                result.Append("▊".Pastel(color));
            }
            result.Append($" {percent,3}%".Pastel(WHITE).PastelBg(BACKGROUND_GREEN));
            return result.ToString();
        }

        private static Color Mix(Color from, Color to, double amount)
        {
            return Color.FromArgb(
                (int)(from.R + (to.R - from.R) * amount),
                (int)(from.G + (to.G - from.G) * amount),
                (int)(from.B + (to.B - from.B) * amount));
        }

        private static IEnumerable<string> Wrap(string text, int width)
        {
            var line = string.Empty;
            foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > width)
                {
                    yield return line;
                    line = word;
                }
                else
                {
                    line = line.Length == 0 ? word : line + " " + word;
                }
            }
            if (line.Length > 0)
            {
                yield return line;
            }
        }
    }
}
