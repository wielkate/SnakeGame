using SnakeGame.Core;
using static SnakeGame.Colors;

namespace SnakeGame
{
    /// <summary>
    /// The board next to the player's, where <see cref="BaselinePlayer"/> plays the same start at the same speed.
    /// Its score is written into the top wall.
    /// </summary>
    internal class BaselineBoard
    {
        private readonly GameSettings settings;
        private readonly Game game;
        private readonly int left;
        private readonly string[,] drawn; // only the cells that change are written again

        internal BaselineBoard(GameSettings settings, Game game, int left)
        {
            this.settings = settings;
            this.game = game;
            this.left = left;
            drawn = new string[game.Width, game.Height];
        }

        internal void Draw()
        {
            var width = settings.BoardWidth * 2;
            var wall = Theme.Board(settings.BoardColor).Pastel(Theme.WallColor(settings.BoardColor)).PastelBg(WALL_BG);
            for (var top = 0; top < settings.BoardHeight; top++)
            {
                for (var column = 0; column < width; column++)
                {
                    if (top == 0 || column == 0 || top == settings.BoardHeight - 1 || column == width - 1)
                    {
                        Console.SetCursorPosition(left + column, top);
                        Console.Write(wall);
                    }
                }
            }
            DrawCells();
            DrawTitle();
        }

        /// <summary>One move. A snake that crashed, or filled the board, stays as it is.</summary>
        internal void Tick()
        {
            if (game.IsOver)
            {
                return;
            }
            game.Tick(BaselinePlayer.Choose(game));
            DrawCells();
            DrawTitle();
        }

        private void DrawTitle()
        {
            var title = $" BASELINE {game.Score}{(game.IsOver ? " OUT" : "")} ";
            Console.SetCursorPosition(left + ((settings.BoardWidth * 2) - title.Length) / 2, 0);
            Console.Write(title.Pastel(game.IsOver ? RED : WHITE).PastelBg(BACKGROUND_GREEN));
        }

        private void DrawCells()
        {
            for (var x = 0; x < game.Width; x++)
            {
                for (var y = 0; y < game.Height; y++)
                {
                    var position = new Position(x, y);
                    var symbol = game[position] switch
                    {
                        CellType.Obstacle => Theme.OBSTACLE.PastelBg(BOARD_BG),
                        // The fruit depends on the cell alone, so it does not change while it lies there
                        CellType.Fruit => Theme.FRUITS[((x * 7) + (y * 13)) % Theme.FRUITS.Length].PastelBg(BOARD_BG),
                        CellType.Snake => (position == game.Head ? Theme.Head(settings.SnakeColor) : Theme.Body(settings.SnakeColor)).PastelBg(BOARD_BG),
                        _ => "·".Pastel(BOARD_DOT).PastelBg(BOARD_BG) + " ".PastelBg(BOARD_BG),
                    };
                    if (drawn[x, y] != symbol)
                    {
                        drawn[x, y] = symbol;
                        Console.SetCursorPosition(left + (x * 2) + 1, y + 1);
                        Console.Write(symbol);
                    }
                }
            }
        }
    }
}
