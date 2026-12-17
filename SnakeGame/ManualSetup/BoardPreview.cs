#nullable disable
using System;
using System.Linq;
using System.Text;
using SnakeGame.Core;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>
    /// A board that plays by itself. Half-block characters put two board cells in one console cell,
    /// so every board size is drawn at the same scale and even the biggest one fits.
    /// </summary>
    internal class BoardPreview
    {
        private const int MaxLength = 12; // a longer snake starts over, so it never traps itself for long

        private static readonly Direction[] directions = System.Enum.GetValues<Direction>();
        private static readonly string[] fruitColors = { RED, ORANGE, YELLOW, BLUE, LIME };

        private readonly GameSettings settings;
        private readonly Random random = new Random();
        private Game game;
        private Backdrop backdrop;
        private (int, int, SnakeColor, BoardStyle) backdropKey;
        private int originX; // where the board starts inside the backdrop, in pixels
        private int originY;

        internal BoardPreview(GameSettings settings)
        {
            this.settings = settings;
            Restart();
        }

        private void Restart()
        {
            // The same playable size as the real game
            game = new Game(settings.BoardWidth - 1, settings.BoardHeight - 2,
                settings.FruitsNumber, settings.ObstaclesNumber, random);
        }

        /// <summary>Moves the snake towards the nearest fruit it can safely step to.</summary>
        internal void Step()
        {
            var fruits = game.Find(CellType.Fruit).ToList();
            var safe = directions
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

        /// <summary>
        /// Draws the board centered in the given area, in front of a pixel-art scene. The wall color follows
        /// the board style, the scene follows the snake color and the board style.
        /// </summary>
        internal void Draw(int left, int top, int width, int height, GameSettings colors)
        {
            var key = (width, height, colors.SnakeColor, colors.BoardColor);
            if (backdrop == null || backdropKey != key)
            {
                backdrop = new Backdrop(width, height * 2, colors.SnakeColor, colors.BoardColor);
                backdropKey = key;
            }

            var columns = game.Width + 2;
            var boardRows = (game.Height + 3) / 2; // walls included, rounded up
            var marginLeft = (width - columns) / 2;
            var marginTop = Math.Max(0, (height - boardRows) / 2);
            originX = marginLeft;
            originY = marginTop * 2;

            // Every row of the area is written, so nothing is left over when the board shrinks
            for (var row = 0; row < height; row++)
            {
                if (top + row >= Console.BufferHeight || left + width > Console.BufferWidth)
                {
                    return;
                }
                Console.SetCursorPosition(left, top + row);
                var boardRow = row - marginTop;
                if (boardRow < 0 || boardRow >= boardRows)
                {
                    Console.Write(backdrop.Row(row, 0, width));
                    continue;
                }

                var line = new StringBuilder(backdrop.Row(row, 0, marginLeft));
                for (var x = 0; x < columns; x++)
                {
                    line.Append(Cell(x, boardRow, colors));
                }
                line.Append(backdrop.Row(row, marginLeft + columns, width));
                Console.Write(line.ToString());
            }
        }

        // Two board rows in one console row
        private string Cell(int x, int row, GameSettings colors)
        {
            var upper = Pixel(x, row * 2, colors);
            var lower = Pixel(x, (row * 2) + 1, colors);
            var dot = upper == BOARD_BG && lower == BOARD_BG && x % 2 == 0;
            return dot ? "·".Pastel(RAIN_TAIL).PastelBg(BOARD_BG) : "▀".Pastel(upper).PastelBg(lower);
        }

        private string Pixel(int x, int y, GameSettings colors)
        {
            if (y > game.Height + 1)
            {
                return backdrop.At(originX + x, originY + y); // below the bottom wall, the scene shows
            }
            if (x == 0 || y == 0 || x == game.Width + 1 || y == game.Height + 1)
            {
                return Theme.WallColor(colors.BoardColor);
            }

            var position = new Position(x - 1, y - 1);
            return game[position] switch
            {
                CellType.Snake => position == game.Head
                    ? Theme.PixelHead(colors.SnakeColor)
                    : Theme.PixelBody(colors.SnakeColor),
                // The color depends on the place, so a fruit keeps it between frames
                CellType.Fruit => fruitColors[(position.X + (position.Y * 3)) % fruitColors.Length],
                CellType.Obstacle => STONE,
                _ => BOARD_BG,
            };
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
