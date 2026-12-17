#nullable disable
using System;
using System.Drawing;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>Falling glyphs drawn behind the welcome plate. Only the cells that change are redrawn.</summary>
    internal class Rain
    {
        private const int TrailLength = 8;
        private const string Glyphs = "01SNAKE:+*~o";
        private const string FruitGlyph = "●";
        private static readonly string[] FruitColors = { RED, ORANGE, YELLOW, BLUE };

        private readonly Random random = new Random();
        private readonly int width;
        private readonly int height;
        private readonly Rectangle plate;
        private readonly Drop[] drops;

        internal Rain(int width, int height, Rectangle plate)
        {
            this.width = width;
            this.height = height;
            this.plate = plate;
            // One drop per two columns, and never the last column or row (writing there can scroll the console).
            drops = new Drop[Math.Max(0, (width - 1) / 2)];
            for (var i = 0; i < drops.Length; i++)
            {
                drops[i] = NewDrop(i * 2, -random.Next(height + TrailLength));
            }
        }

        /// <summary>Draws the first frame, so the screen is not empty while the first drops fall.</summary>
        internal void Prime()
        {
            foreach (var drop in drops)
            {
                for (var rank = 0; rank < TrailLength; rank++)
                {
                    Draw(drop, rank);
                }
            }
        }

        /// <summary>Moves every drop that is due one row down.</summary>
        internal void Step()
        {
            foreach (var drop in drops)
            {
                if (++drop.Counter < drop.Interval)
                {
                    continue;
                }
                drop.Counter = 0;
                drop.Head++;

                // Only the cells that cross a shade boundary change: head, 1, 2 and the first tail cell.
                Draw(drop, 0);
                Draw(drop, 1);
                Draw(drop, 2);
                Draw(drop, 4);
                Erase(drop.Column, drop.Head - TrailLength);

                if (drop.Head - TrailLength >= height)
                {
                    Respawn(drop);
                }
            }
        }

        private Drop NewDrop(int column, int head)
        {
            return new Drop
            {
                Column = column,
                Head = head,
                Interval = random.Next(3, 8),
                Seed = random.Next(Glyphs.Length),
                FruitColor = random.Next(7) == 0 ? FruitColors[random.Next(FruitColors.Length)] : null
            };
        }

        private void Respawn(Drop drop)
        {
            var fresh = NewDrop(drop.Column, -random.Next(height / 2 + 1));
            drop.Head = fresh.Head;
            drop.Interval = fresh.Interval;
            drop.Seed = fresh.Seed;
            drop.FruitColor = fresh.FruitColor;
            drop.Counter = 0;
        }

        private void Draw(Drop drop, int rank)
        {
            var row = drop.Head - rank;
            if (!IsVisible(drop.Column, row))
            {
                return;
            }

            string cell;
            if (rank == 0 && drop.FruitColor != null)
            {
                cell = FruitGlyph.Pastel(drop.FruitColor);
            }
            else
            {
                var glyph = Glyphs[(row * 7 + drop.Column * 3 + drop.Seed) % Glyphs.Length];
                cell = glyph.ToString().Pastel(ShadeOf(rank));
            }
            Console.SetCursorPosition(drop.Column, row);
            Console.Write(cell.PastelBg(BACKGROUND_GREEN));
        }

        private void Erase(int column, int row)
        {
            if (!IsVisible(column, row))
            {
                return;
            }
            Console.SetCursorPosition(column, row);
            Console.Write(" ".PastelBg(BACKGROUND_GREEN));
        }

        private bool IsVisible(int column, int row)
        {
            return row >= 0 && row < height - 1 && column < width - 1 && !plate.Contains(column, row);
        }

        private static string ShadeOf(int rank)
        {
            if (rank == 0)
            {
                return RAIN_HEAD;
            }
            if (rank == 1)
            {
                return GREEN;
            }
            return rank < 4 ? RAIN_MID : RAIN_TAIL;
        }

        private class Drop
        {
            internal int Column;
            internal int Head;
            internal int Interval;
            internal int Counter;
            internal int Seed;
            internal string FruitColor;
        }
    }
}
