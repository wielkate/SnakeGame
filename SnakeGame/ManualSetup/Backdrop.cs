#nullable disable
using System;
using System.Collections.Generic;
using System.Text;
using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>
    /// Pixel-art scenery behind the board of the manual setup. The snake color picks the scene
    /// (forest, enchanted mountains, snow) and the board style picks the time of day (night, dusk, day),
    /// so the picture always follows the colors the player chose. It is drawn once into a grid of pixels;
    /// two pixels share one console cell, like on the board.
    /// </summary>
    internal class Backdrop
    {
        private const int GroundRows = 7;
        private const int SoilRows = 2;
        private const int SkyBands = 6;

        private static readonly string[] Moon =
        {
            ".OOO.",
            "OOOOO",
            "OOOOO",
            "OOOOO",
            ".OOO.",
        };

        // T: needles or leaves, L: the lit side, K: trunk
        private static readonly string[] SmallPine =
        {
            "...T...",
            "..LTT..",
            "..LTT..",
            ".LTTTT.",
            ".LTTTT.",
            "LTTTTTT",
            "LTTTTTT",
            "...K...",
            "...K...",
        };

        private static readonly string[] BigPine =
        {
            "....T....",
            "...LTT...",
            "...LTT...",
            "..LTTTT..",
            "..LTTTT..",
            ".LTTTTTT.",
            ".LTTTTTT.",
            "LTTTTTTTT",
            "LTTTTTTTT",
            "....K....",
            "....K....",
            "....K....",
        };

        private static readonly string[] RoundTree =
        {
            "..TTT..",
            ".TLTTT.",
            "TLTTTTT",
            "TTTTTTT",
            ".TTTTT.",
            "...K...",
            "...K...",
        };

        private static readonly string[] Bush =
        {
            ".TTT.",
            "TLTTT",
            "TTTTT",
        };

        private readonly int width;
        private readonly int height;
        private readonly Palette palette;
        private readonly string[] pixels;
        private readonly Dictionary<(int, int, int), string> cache = new Dictionary<(int, int, int), string>();

        /// <param name="width">Columns of the area.</param>
        /// <param name="height">Pixel rows of the area, which is two for every console row.</param>
        internal Backdrop(int width, int height, SnakeColor snake, BoardStyle style)
        {
            this.width = width;
            this.height = height;
            palette = PaletteFor(snake, style);
            pixels = new string[width * height];
            Paint(snake != SnakeColor.Green, snake == SnakeColor.Green);
        }

        /// <summary>The dark ground color of a scene, used behind the text under the board.</summary>
        internal static string Soil(GameSettings settings) => PaletteFor(settings.SnakeColor, settings.BoardColor).Soil;

        /// <summary>The color of one pixel. Anything outside of the area is soil.</summary>
        internal string At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
            {
                return palette.Soil;
            }
            return pixels[(y * width) + x];
        }

        /// <summary>One console row of the picture, from the column start up to (not including) end.</summary>
        internal string Row(int row, int start, int end)
        {
            if (start >= end)
            {
                return string.Empty;
            }

            var key = (row, start, end);
            if (!cache.TryGetValue(key, out var text))
            {
                text = Render(row, start, end);
                cache[key] = text;
            }
            return text;
        }

        private string Render(int row, int start, int end)
        {
            var text = new StringBuilder();
            var run = new StringBuilder();
            string runFront = null;
            string runBack = null;

            for (var x = start; x < end; x++)
            {
                var upper = At(x, row * 2);
                var lower = At(x, (row * 2) + 1);
                // Equal pixels are a plain space, different ones a half block with the upper pixel in front
                var glyph = upper == lower ? " " : "▀";

                if (run.Length > 0 && (upper != runFront || lower != runBack))
                {
                    text.Append(run.ToString().Pastel(runFront).PastelBg(runBack));
                    run.Clear();
                }
                runFront = upper;
                runBack = lower;
                run.Append(glyph);
            }

            text.Append(run.ToString().Pastel(runFront).PastelBg(runBack));
            return text.ToString();
        }

        private void Paint(bool peaks, bool roundTrees)
        {
            var groundTop = Math.Max(1, height - GroundRows);
            var soilTop = height - SoilRows;

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    pixels[(y * width) + x] = y < groundTop ? Sky(x, y, groundTop) : Ground(x, y, groundTop, soilTop);
                }
            }

            Glow(3, 4, 6, groundTop);
            Stamp(Moon, 1, 2 + Moon.Length - 1, ch => palette.Light);

            // A paler ridge far behind the hills, so the horizon has depth
            for (var x = 0; x < width; x++)
            {
                var far = 9 + (int)Math.Round((2.0 * Math.Sin((x * 0.17) + 2.0)) + (1.5 * Math.Sin(x * 0.41)));
                for (var y = Math.Max(0, groundTop - far); y < groundTop; y++)
                {
                    pixels[(y * width) + x] = Mix(palette.Far, palette.SkyLow, 0.45);
                }
            }

            // Hills or peaks on the horizon. Tall peaks get a light cap.
            for (var x = 0; x < width; x++)
            {
                var high = peaks ? PeakHeight(x) : HillHeight(x);
                for (var y = Math.Max(0, groundTop - high); y < groundTop; y++)
                {
                    var capped = peaks && high >= 12 && y < groundTop - high + 2;
                    pixels[(y * width) + x] = capped ? palette.Cap : palette.Far;
                }
            }

            // Tufts of grass in front of the hills
            for (var x = 0; x < width; x++)
            {
                if (groundTop > 0 && Hash(x, 7) % 3 == 0)
                {
                    pixels[((groundTop - 1) * width) + x] = Mix(palette.Ground, palette.TreeLit, 0.5);
                }
            }

            // Small trees far away, all in one color
            for (var x = -2; x < width; x += 5)
            {
                Stamp(SmallPine, x + (Hash(x, 1) % 4), groundTop, ch => palette.Back);
            }

            // Mist over the foot of the hills
            for (var y = Math.Max(0, groundTop - 4); y < groundTop; y++)
            {
                var strength = 0.06 + (0.05 * (y - (groundTop - 4)));
                for (var x = 0; x < width; x++)
                {
                    pixels[(y * width) + x] = Mix(pixels[(y * width) + x], palette.Light, strength);
                }
            }

            // Trees halfway, between the far ones and the big ones
            for (var x = -3; x < width; x += 9)
            {
                Stamp(SmallPine, x + (Hash(x, 5) % 4), groundTop + 1,
                    ch => ch == 'T' ? Mix(palette.Back, palette.Tree, 0.5) : ch == 'L' ? Mix(palette.Back, palette.TreeLit, 0.5) : palette.Trunk);
            }

            // Bigger trees in front, standing a little lower on the ground
            for (var x = -4; x < width; x += 10)
            {
                var kind = Hash(x, 3) % 3;
                var sprite = roundTrees && kind == 2 ? RoundTree : kind == 1 ? SmallPine : BigPine;
                Stamp(sprite, x + (Hash(x, 2) % 5), groundTop + 3,
                    ch => ch == 'T' ? palette.Tree : ch == 'L' ? palette.TreeLit : palette.Trunk);
            }

            // Bushes at the feet of the big trees
            for (var x = 1; x < width; x += 6)
            {
                if (Hash(x, 9) % 3 != 0)
                {
                    Stamp(Bush, x + (Hash(x, 11) % 4), groundTop + 4, ch => ch == 'L' ? palette.TreeLit : palette.Tree);
                }
            }

            // Fireflies, sparkles or flowers near the ground
            for (var y = Math.Max(0, groundTop - 10); y < groundTop + 2; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    if (Hash((x * 3) + 5, y) % 31 == 0)
                    {
                        pixels[(y * width) + x] = palette.Accent;
                    }
                }
            }
        }

        /// <summary>A soft halo around a light in the sky: the sky gets paler the closer it is.</summary>
        private void Glow(int centerX, int centerY, int radius, int groundTop)
        {
            for (var y = Math.Max(0, centerY - radius); y <= centerY + radius && y < groundTop; y++)
            {
                for (var x = Math.Max(0, centerX - radius); x <= centerX + radius && x < width; x++)
                {
                    var distance = Math.Sqrt(((x - centerX) * (x - centerX)) + ((y - centerY) * (y - centerY)));
                    if (distance < radius)
                    {
                        pixels[(y * width) + x] = Mix(pixels[(y * width) + x], palette.Light, 0.22 * (1 - (distance / radius)));
                    }
                }
            }
        }

        private string Sky(int x, int y, int groundTop)
        {
            // A few flat bands instead of a smooth gradient, which is what pixel art looks like
            var band = y * SkyBands / groundTop;
            var color = Mix(palette.SkyTop, palette.SkyLow, band / (double)(SkyBands - 1));
            if (palette.Stars && y < groundTop / 2 && Hash(x, y) % 29 == 0)
            {
                return Mix(color, palette.Light, 0.6);
            }
            return color;
        }

        private string Ground(int x, int y, int groundTop, int soilTop)
        {
            if (y >= soilTop)
            {
                return palette.Soil;
            }
            if (y == soilTop - 1)
            {
                return Mix(palette.Ground, palette.Soil, 0.5);
            }
            if (y == groundTop)
            {
                return Mix(palette.Ground, palette.TreeLit, 0.5); // grass on the edge
            }
            return Hash(x, y) % 5 == 0 ? Mix(palette.Ground, palette.TreeLit, 0.35) : palette.Ground;
        }

        private static int HillHeight(int x) =>
            5 + (int)Math.Round((2.5 * Math.Sin(x * 0.33)) + (1.5 * Math.Sin((x * 0.11) + 1.0)));

        private static int PeakHeight(int x)
        {
            var phase = (x + 3) % 12;
            var slope = phase < 6 ? phase : 12 - phase;
            return 4 + (slope * 2) + (Hash((x + 3) / 12, 3) % 4);
        }

        /// <summary>Draws a sprite whose last row is on the given row. A dot is see-through.</summary>
        private void Stamp(string[] sprite, int left, int bottom, Func<char, string> paint)
        {
            for (var row = 0; row < sprite.Length; row++)
            {
                var y = bottom - (sprite.Length - 1) + row;
                for (var column = 0; column < sprite[row].Length; column++)
                {
                    var x = left + column;
                    if (sprite[row][column] != '.' && x >= 0 && x < width && y >= 0 && y < height)
                    {
                        pixels[(y * width) + x] = paint(sprite[row][column]);
                    }
                }
            }
        }

        // The same place always gives the same number, so the scenery does not change when it is drawn again
        private static int Hash(int a, int b)
        {
            unchecked
            {
                var h = (a * 73856093) ^ (b * 19349663);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return h & 0x7fffffff;
            }
        }

        private static string Mix(string first, string second, double amount)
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

        private sealed record Palette(
            string SkyTop, string SkyLow, string Light, string Far, string Cap, string Back,
            string Tree, string TreeLit, string Trunk, string Ground, string Soil, string Accent, bool Stars);

        private static Palette PaletteFor(SnakeColor snake, BoardStyle style) => (snake, style) switch
        {
            // Forest
            (SnakeColor.Green, BoardStyle.Dim) => new Palette(
                "04140c", "0e2e22", "d8f0d0", "173f2b", "173f2b", "123824",
                "1a4a2c", "2c6e40", "3a2a1f", "1c4426", "0a1a0f", "f2e27a", true),
            (SnakeColor.Green, BoardStyle.Normal) => new Palette(
                "193a46", "8aa05c", "f4e9a8", "2f5a3c", "2f5a3c", "2a6a3a",
                "2f7d45", "4fa05a", "5a4030", "3a7a3c", "0f2012", "f2e27a", false),
            (SnakeColor.Green, BoardStyle.Bright) => new Palette(
                "5fa9d6", "bfe3d0", "fff3b0", "5f9a74", "5f9a74", "4f9a52",
                "3f9a4a", "7bc85c", "6a4a34", "5aaa48", "12281a", "f06a8a", false),

            // Enchanted mountains
            (SnakeColor.Violet, BoardStyle.Dim) => new Palette(
                "0b0720", "2a1850", "e4d4ff", "2a1d4a", "6a54a0", "20163c",
                "2e1f55", "5b3fa0", "2a1d2f", "2a1d4a", "120d1c", "e6a0ff", true),
            (SnakeColor.Violet, BoardStyle.Normal) => new Palette(
                "2b1a55", "b56a9a", "ffd9e8", "5a3f8a", "d9b0d8", "4a3378",
                "4f3a90", "8a68c8", "3a2438", "5a4590", "150f1f", "ffd0f0", false),
            (SnakeColor.Violet, BoardStyle.Bright) => new Palette(
                "8a7ae0", "e6d4f5", "fff6d0", "9a82d0", "f4eefc", "7f68c0",
                "6a52b0", "a58ce0", "5a4058", "8a70c8", "181022", "ffb0d8", false),

            // Snow
            (SnakeColor.White, BoardStyle.Dim) => new Palette(
                "050b14", "16283c", "e8f0ff", "1c2c42", "a8c0dc", "182638",
                "24384f", "7a9ab8", "2a2a30", "26384c", "10161c", "cfe4ff", true),
            (SnakeColor.White, BoardStyle.Normal) => new Palette(
                "2a4060", "a8bcd0", "fff0d8", "50688a", "e8f0f8", "42587a",
                "3a5878", "c8dcea", "4a4048", "7f98b4", "12181e", "ffffff", false),
            _ => new Palette(
                "7fb4e0", "e4f0fa", "fffbe8", "a0b8d4", "ffffff", "88a4c4",
                "5a82a8", "ffffff", "6a5a58", "cfe0ee", "1a2430", "ffffff", false),
        };
    }
}
