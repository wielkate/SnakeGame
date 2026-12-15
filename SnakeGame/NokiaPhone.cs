using System;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>
    /// A Nokia phone in pixel art with a snake game on its screen. The body has a metal-blue gradient, the
    /// screen a green LCD gradient, and the snake on it plays by itself and eats a fruit as the loading goes on.
    /// </summary>
    internal sealed class NokiaPhone
    {
        internal const int Width = 26;
        internal const int Height = 48; // pixels, two to a console row
        internal const int Rows = Height / 2;

        private const int BodyTop = 3; // above it is only the antenna
        private const int TopRadius = 4;
        private const int BottomRadius = 5;

        private const int LcdLeft = 5;
        private const int LcdTop = 13;
        private const int LcdWidth = 16;
        private const int LcdHeight = 15;
        private const int FirstScreenRow = LcdTop / 2; // the console rows the screen is on
        private const int LastScreenRow = (LcdTop + LcdHeight - 1) / 2;

        // The playing field is inside a border, under the score
        private const int FieldLeft = 7;
        private const int FieldTop = 21;
        private const int FieldColumns = 12;
        private const int FieldRows = 5;
        private const int Cells = FieldColumns * FieldRows;
        private const int FirstFruit = 5;
        private const int FruitEvery = 10;
        private const int FruitScore = 7;

        private const string Edge = "16222e";
        private const string BodyLight = "7ea3c8";
        private const string BodyDark = "2d4762";
        private const string AntennaLight = "566a80";
        private const string AntennaDark = "27323f";
        private const string Logo = "16283a";
        private const string Bezel = "121a24";
        private const string BezelShadow = "0b1018";
        private const string BezelShine = "34465a";
        private const string KeyLight = "bccbd9";
        private const string KeyMiddle = "9db0c4";
        private const string KeyShadow = "5a6e86";
        private const string LcdLight = "b9d99a";
        private const string LcdDark = "94b676";
        private const string Ink = "1d2a19";

        private static readonly string[][] LogoLetters =
        {
            new[] { "X..X", "XX.X", "X.XX", "X..X", "X..X" }, // N
            new[] { "XXX", "X.X", "X.X", "X.X", "XXX" }, // O
            new[] { "X.X", "X.X", "XX.", "X.X", "X.X" }, // K
            new[] { "X", "X", "X", "X", "X" },           // I
            new[] { ".X.", "X.X", "XXX", "X.X", "X.X" }, // A
        };

        private static readonly string[][] Digits =
        {
            new[] { "XXX", "X.X", "X.X", "X.X", "XXX" },
            new[] { ".X.", "XX.", ".X.", ".X.", "XXX" },
            new[] { "XXX", "..X", "XXX", "X..", "XXX" },
            new[] { "XXX", "..X", "XXX", "..X", "XXX" },
            new[] { "X.X", "X.X", "XXX", "..X", "..X" },
            new[] { "XXX", "X..", "XXX", "..X", "XXX" },
            new[] { "XXX", "X..", "XXX", "X.X", "XXX" },
            new[] { "XXX", "..X", "..X", "..X", "..X" },
            new[] { "XXX", "X.X", "XXX", "X.X", "XXX" },
            new[] { "XXX", "X.X", "XXX", "..X", "XXX" },
        };

        private readonly string[] body = new string[Width * Height];

        internal NokiaPhone()
        {
            Array.Fill(body, BACKGROUND_GREEN);
            DrawAntenna();
            DrawBody();
            DrawLogo();
            DrawBezel();
            DrawKeys();
        }

        /// <summary>Draws the whole phone with the snake at the given loading percent.</summary>
        internal void Draw(int left, int top, int percent, bool blink) =>
            DrawRows(left, top, 0, Rows - 1, percent, blink);

        /// <summary>Draws only the console rows that hold the screen, which is all that changes while loading.</summary>
        internal void DrawScreen(int left, int top, int percent, bool blink) =>
            DrawRows(left, top, FirstScreenRow, LastScreenRow, percent, blink);

        private void DrawRows(int left, int top, int first, int last, int percent, bool blink)
        {
            // The snake walks the field row by row, so it is at the last cell when the loading is done
            var head = Math.Clamp(percent, 0, 100) * (Cells - 1) / 100;
            for (var row = first; row <= last; row++)
            {
                Console.SetCursorPosition(left, top + row);
                Console.Write(HalfBlocks.Row((x, y) => PixelAt(x, y, head, blink), row, 0, Width));
            }
        }

        private string PixelAt(int x, int y, int head, bool blink)
        {
            var onScreen = x >= LcdLeft && x < LcdLeft + LcdWidth && y >= LcdTop && y < LcdTop + LcdHeight;
            return onScreen ? ScreenPixel(x, y, head, blink) : body[(y * Width) + x];
        }

        private static int Eaten(int head) => head < FirstFruit ? 0 : ((head - FirstFruit) / FruitEvery) + 1;

        private static string ScreenPixel(int x, int y, int head, bool blink)
        {
            var eaten = Eaten(head);

            var score = (eaten * FruitScore).ToString("D3");
            for (var digit = 0; digit < score.Length; digit++)
            {
                var column = x - (FieldLeft + (digit * 4));
                var row = y - (LcdTop + 1);
                if (column >= 0 && column < 3 && row >= 0 && row < 5 && Digits[score[digit] - '0'][row][column] == 'X')
                {
                    return Ink;
                }
            }

            var inFrame = x >= FieldLeft - 1 && x <= FieldLeft + FieldColumns && y >= FieldTop - 1 && y <= FieldTop + FieldRows;
            if (inFrame)
            {
                var inField = x >= FieldLeft && x < FieldLeft + FieldColumns && y >= FieldTop && y < FieldTop + FieldRows;
                if (!inField)
                {
                    return Ink; // the border
                }

                // Cells are numbered along the way the snake goes: left to right, then right to left
                var fieldRow = y - FieldTop;
                var fieldColumn = x - FieldLeft;
                var index = (fieldRow * FieldColumns) + (fieldRow % 2 == 0 ? fieldColumn : FieldColumns - 1 - fieldColumn);
                var length = 3 + eaten;
                if (index <= head && index > head - length)
                {
                    return Ink;
                }
                if (index > head && index % FruitEvery == FirstFruit && blink)
                {
                    return Ink;
                }
            }

            return HalfBlocks.Mix(LcdLight, LcdDark, (y - LcdTop) / (double)(LcdHeight - 1));
        }

        private void DrawAntenna()
        {
            for (var y = 0; y < BodyTop; y++)
            {
                Set(19, y, AntennaLight);
                Set(20, y, AntennaDark);
                Set(21, y, AntennaDark);
            }
        }

        private void DrawBody()
        {
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    if (!Inside(x, y))
                    {
                        continue;
                    }
                    var edge = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
                    Set(x, y, edge ? Edge : BodyColor(x, y));
                }
            }
        }

        // Light at the top and dark at the bottom, a bright strip on the left and a shadow on the right
        private static string BodyColor(int x, int y)
        {
            var color = HalfBlocks.Mix(BodyLight, BodyDark, (y - BodyTop) / (double)(Height - 1 - BodyTop));
            if (y == BodyTop + 1 || x == 1)
            {
                return HalfBlocks.Mix(color, "ffffff", 0.22);
            }
            return x == Width - 2 ? HalfBlocks.Mix(color, "000000", 0.25) : color;
        }

        // Rounded corners, a little more at the bottom
        private static bool Inside(int x, int y)
        {
            if (x < 0 || x >= Width || y < BodyTop || y >= Height)
            {
                return false;
            }
            if (y < BodyTop + TopRadius)
            {
                return InCorner(x, y, TopRadius, BodyTop + TopRadius);
            }
            return y < Height - BottomRadius || InCorner(x, y, BottomRadius, Height - BottomRadius);
        }

        private static bool InCorner(int x, int y, int radius, int centerY)
        {
            if (x >= radius && x < Width - radius)
            {
                return true;
            }
            var centerX = x < radius ? radius : Width - radius;
            var dx = x + 0.5 - centerX;
            var dy = y + 0.5 - centerY;
            return (dx * dx) + (dy * dy) <= radius * radius;
        }

        private void DrawLogo()
        {
            var total = LogoLetters.Length - 1;
            foreach (var letter in LogoLetters)
            {
                total += letter[0].Length;
            }

            var left = (Width - total) / 2;
            foreach (var letter in LogoLetters)
            {
                for (var row = 0; row < letter.Length; row++)
                {
                    for (var column = 0; column < letter[row].Length; column++)
                    {
                        if (letter[row][column] == 'X')
                        {
                            Set(left + column, 5 + row, Logo);
                        }
                    }
                }
                left += letter[0].Length + 1;
            }
        }

        private void DrawBezel()
        {
            // A dark frame around the screen, shadowed on the top and left, lit on the bottom and right
            for (var y = 11; y <= 29; y++)
            {
                for (var x = 3; x <= 22; x++)
                {
                    Set(x, y, y == 11 || x == 3 ? BezelShadow : y == 29 || x == 22 ? BezelShine : Bezel);
                }
            }
        }

        private void DrawKeys()
        {
            Key(3, 31, 5, 3, true);
            Key(9, 31, 8, 3, true);
            Key(18, 31, 5, 3, true);
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    Key(2 + (column * 8), 35 + (row * 3), 6, 2, false);
                }
            }
        }

        // Lit on top and shadowed below, so it looks like it stands out of the body
        private void Key(int left, int top, int width, int height, bool rounded)
        {
            for (var row = 0; row < height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    var corner = (row == 0 || row == height - 1) && (column == 0 || column == width - 1);
                    if (rounded && corner)
                    {
                        continue;
                    }
                    Set(left + column, top + row, row == 0 ? KeyLight : row == height - 1 ? KeyShadow : KeyMiddle);
                }
            }
        }

        private void Set(int x, int y, string color)
        {
            if (x >= 0 && x < Width && y >= 0 && y < Height)
            {
                body[(y * Width) + x] = color;
            }
        }
    }
}
