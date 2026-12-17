#nullable disable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>
    /// A shimmering gradient LOADING title above a gradient progress bar with a stage line and a fact,
    /// and a green LCD screen with a classic snake that plays by itself under them.
    /// </summary>
    internal static class LoadingScreen
    {
        private const string Word = "LOADING";
        private const int GlyphWidth = 5;
        private const int GlyphHeight = 5;
        private const int FrameMilliseconds = 40;
        private const int BlinkFrames = 6;
        private const int SnakeEveryFrames = 4;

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

        private const string Fact = "Nokia made Snake famous by preloading it on the Nokia 6110 in 1997.";

        /// <summary>The loading screen as the game shows it between setup and play. The settings are not needed yet.</summary>
        internal static void Show(SnakeGame.Core.GameSettings settings)
        {
            Console.CursorVisible = false;
            Sounds.countdownSound.Play();
            Terminal.Clear(BACKGROUND_GREEN);
            Run(Fact);
            Sounds.countdownSound.Stop();
        }

        /// <summary>Runs the loading animation from 0 to 100 percent. The console must already be cleared.</summary>
        internal static void Run(string fact)
        {
            var width = Console.WindowWidth;
            var pixelWidth = width >= TitleColumns * 2 + 4 ? 2 : 1; // a console cell is about twice as tall as wide
            var titleWidth = TitleColumns * pixelWidth;
            var showTitle = titleWidth <= width;
            var barLength = Math.Max(1, Math.Min(titleWidth, width - 12));
            var titleLeft = Math.Max(0, (width - titleWidth) / 2);
            var barLeft = Math.Max(0, (width - (barLength + 5)) / 2); // 5 is " 100%"

            var stageWidth = Stages.Max(stage => stage.Length);
            var factWidth = Math.Max(20, Math.Min(width - 4, barLength + 10));
            var factLines = new[] { "Did you know?" }.Concat(Wrap(fact, factWidth)).ToList();

            // The title, the bar with its stage and the fact, and the game screen under them if the window has room
            var textHeight = GlyphHeight + 2 + 3 + factLines.Count;
            var showScreen = width > SnakeScreen.Columns && Console.WindowHeight > textHeight + 1 + SnakeScreen.Rows;
            var top = Math.Max(0, (Console.WindowHeight - textHeight - (showScreen ? 1 + SnakeScreen.Rows : 0)) / 2);
            var barRow = top + GlyphHeight + 2;
            var factRow = barRow + 3;
            foreach (var line in factLines)
            {
                WriteCentered(line, factRow++, GREEN, width);
            }

            var screen = showScreen ? new SnakeScreen() : null;
            var screenTop = factRow + 2; // empty lines above the screen
            var screenLeft = (width - SnakeScreen.Columns) / 2;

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
                if (screen != null)
                {
                    if (percent % SnakeEveryFrames == 0)
                    {
                        screen.Step();
                    }
                    screen.Draw(screenLeft, screenTop, blink);
                }
                Thread.Sleep(FrameMilliseconds);
            }
        }

        private static void WriteCentered(string text, int row, string color, int width)
        {
            if (row >= Console.WindowHeight - 1)
            {
                return;
            }
            Console.SetCursorPosition(Math.Max(0, (width - text.Length) / 2), row);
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
                        : lit ? GREEN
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