#nullable disable
using System;
using System.Linq;
using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>
    /// A green LCD with a classic snake game that plays by itself: dark chunky pixels on a green gradient,
    /// a frame around the field, one blinking fruit and no score. The rules are the ones of the real game.
    /// </summary>
    internal sealed class SnakeScreen
    {
        internal const int FieldColumns = 20;
        internal const int FieldRows = 7;

        private const int CellSize = 2; // pixels, so a cell looks square in the console
        private const int Padding = 1;  // between the edge of the screen and the frame
        private const int MaxLength = 12; // a longer snake starts over, so it never traps itself for long

        internal const int Columns = (FieldColumns * CellSize) + (2 * (Padding + 1));
        internal const int PixelRows = (FieldRows * CellSize) + (2 * (Padding + 1));
        internal const int Rows = PixelRows / 2;

        private const string LcdLight = "b9d99a";
        private const string LcdDark = "94b676";
        private const string Ink = "1d2a19";

        private static readonly Direction[] Directions = System.Enum.GetValues<Direction>();

        private readonly Random random = new Random();
        private Game game;

        internal SnakeScreen()
        {
            Restart();
        }

        private void Restart() => game = new Game(FieldColumns, FieldRows, 1, 0, random);

        /// <summary>Moves the snake one cell towards the fruit, around the walls and its own body.</summary>
        internal void Step()
        {
            var fruits = game.Find(CellType.Fruit).ToList();
            var safe = Directions
                .Where(direction => !IsOpposite(direction) && IsSafe(Next(game.Head, direction)))
                .OrderBy(direction => fruits.Min(fruit => Distance(Next(game.Head, direction), fruit)))
                .ToList();

            if (safe.Count == 0 || game.Snake.Count >= MaxLength)
            {
                Restart();
                return;
            }

            game.Tick(safe[0]);
            if (game.IsOver)
            {
                Restart();
            }
        }

        /// <summary>Draws the screen with its top left corner at the given console position.</summary>
        internal void Draw(int left, int top, bool blink)
        {
            for (var row = 0; row < Rows; row++)
            {
                Console.SetCursorPosition(left, top + row);
                Console.Write(HalfBlocks.Row((x, y) => ColorAt(x, y, blink), row, 0, Columns));
            }
        }

        private string ColorAt(int x, int y, bool blink)
        {
            var frame = Padding;
            var field = Padding + 1;
            if (x >= frame && x < Columns - frame && y >= frame && y < PixelRows - frame)
            {
                if (x < field || x >= Columns - field || y < field || y >= PixelRows - field)
                {
                    return Ink; // the frame
                }

                var pixelX = x - field;
                var pixelY = y - field;
                var cell = game[new Position(pixelX / CellSize, pixelY / CellSize)];
                if (cell == CellType.Snake)
                {
                    return Ink;
                }
                // A fruit is two pixels on a diagonal, and it blinks
                if (cell == CellType.Fruit && blink && pixelX % CellSize == pixelY % CellSize)
                {
                    return Ink;
                }
            }

            return HalfBlocks.Mix(LcdLight, LcdDark, y / (double)(PixelRows - 1));
        }

        private bool IsSafe(Position next)
        {
            if (next.X < 0 || next.Y < 0 || next.X >= game.Width || next.Y >= game.Height)
            {
                return false;
            }
            return game[next] == CellType.Free || game[next] == CellType.Fruit;
        }

        private bool IsOpposite(Direction direction) => (game.Direction, direction) is
            (Direction.Up, Direction.Down) or (Direction.Down, Direction.Up) or
            (Direction.Left, Direction.Right) or (Direction.Right, Direction.Left);

        private static int Distance(Position a, Position b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

        private static Position Next(Position p, Direction direction) => direction switch
        {
            Direction.Up => p with { Y = p.Y - 1 },
            Direction.Down => p with { Y = p.Y + 1 },
            Direction.Left => p with { X = p.X - 1 },
            _ => p with { X = p.X + 1 },
        };
    }
}
