using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Pastel;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    /// <summary>Draws a <see cref="Game"/> and feeds it the arrow keys.</summary>
    internal class ConsoleGame
    {
        private const int PanelWidth = 26;
        private const int PanelGap = 3;
        private const int FlashTicks = 3;

        private readonly GameSettings settings;
        private readonly Random random = new Random();
        private readonly Game game;
        private readonly HashSet<Position> drawnFruits = new HashSet<Position>();
        private int scoreTop;
        private int panelBottom;

        internal ConsoleGame(GameSettings settings)
        {
            this.settings = settings;
            // The walls take two rows, and one column of the double-width grid
            game = new Game(settings.BoardWidth - 1, settings.BoardHeight - 2,
                settings.FruitsNumber, settings.ObstaclesNumber, random);
        }

        private int PanelLeft => (settings.BoardWidth * 2) + PanelGap;

        internal void Play()
        {
            Console.CursorVisible = false;
            DrawBoard();
            DrawPanel();
            var direction = game.Direction;
            var flash = 0;

            while (!game.IsOver)
            {
                direction = ReadDirection(direction);
                var tail = game.Snake.Last();
                var oldHead = game.Head;
                var result = game.Tick(direction);

                if (result == TickResult.HitWall || result == TickResult.HitSelf || result == TickResult.HitObstacle)
                {
                    End(result);
                    return;
                }

                if (game[tail] == CellType.Free)
                {
                    DrawFree(tail);
                }
                Draw(oldHead, Theme.Body(settings.SnakeColor));
                Draw(game.Head, Theme.Head(settings.SnakeColor));

                if (result == TickResult.AteFruit || result == TickResult.Won)
                {
                    pickSound.Play();
                    DrawNewFruit();
                    DrawScore(true);
                    flash = FlashTicks;
                }
                else if (flash > 0 && --flash == 0)
                {
                    DrawScore(false);
                }

                if (result == TickResult.Won)
                {
                    End(result);
                    return;
                }

                Thread.Sleep(Theme.Delay(settings.Speed));
            }
        }

        private static Direction ReadDirection(Direction current)
        {
            if (!Console.KeyAvailable)
            {
                return current;
            }

            return Console.ReadKey(true).Key switch
            {
                ConsoleKey.LeftArrow => Direction.Left,
                ConsoleKey.RightArrow => Direction.Right,
                ConsoleKey.UpArrow => Direction.Up,
                ConsoleKey.DownArrow => Direction.Down,
                _ => current,
            };
        }

        private void DrawBoard()
        {
            var width = settings.BoardWidth * 2;
            var wall = Theme.Board(settings.BoardColor).Pastel(Theme.WallColor(settings.BoardColor)).PastelBg(WALL_BG);
            var dot = FreeDot.Pastel(BOARD_DOT).PastelBg(BOARD_BG);
            var empty = " ".PastelBg(BOARD_BG);

            for (var top = 0; top < settings.BoardHeight; top++)
            {
                for (var left = 0; left < width; left++)
                {
                    var isWall = top == 0 || left == 0 || top == settings.BoardHeight - 1 || left == width - 1;
                    Console.SetCursorPosition(left, top);
                    Console.Write(isWall ? wall : (left % 2 == 1 ? dot : empty));
                }
            }

            foreach (var part in game.Snake)
            {
                Draw(part, Theme.Body(settings.SnakeColor));
            }
            Draw(game.Head, Theme.Head(settings.SnakeColor));

            foreach (var obstacle in game.Find(CellType.Obstacle))
            {
                Draw(obstacle, Theme.OBSTACLE);
            }

            foreach (var fruit in game.Find(CellType.Fruit))
            {
                Draw(fruit, RandomFruit());
            }
        }

        private void DrawPanel()
        {
            var row = 0;
            foreach (var line in AsciiArt.Render("Snake"))
            {
                WritePanelLine(row++, line, WHITE);
            }

            row++;
            WritePanelLine(row++, "SCORE", MUTED);
            scoreTop = row;
            row += DrawScore(false);

            row++;
            WritePanelLine(row++, new string('─', PanelWidth), PLATE_BORDER);
            WritePanelLine(row++, "Settings", MUTED);
            foreach (var (label, value) in SettingRows())
            {
                WriteSettingRow(row++, label, value);
            }

            row++;
            WritePanelLine(row++, "arrows steer", MUTED);
            panelBottom = row;
        }

        private (string Label, string Value)[] SettingRows()
        {
            return new[]
            {
                ("Board", $"{settings.BoardWidth} x {settings.BoardHeight}"),
                ("Obstacles", settings.ObstaclesNumber.ToString()),
                ("Fruits", settings.FruitsNumber.ToString()),
                ("Snake", settings.SnakeColor.ToString()),
                ("Speed", settings.Speed.ToString()),
                ("Walls", settings.BoardColor.ToString()),
            };
        }

        /// <summary>Draws the big score and returns how many rows it takes.</summary>
        private int DrawScore(bool flash)
        {
            var lines = AsciiArt.Render(game.Score.ToString());
            for (var i = 0; i < lines.Length; i++)
            {
                WritePanelLine(scoreTop + i, lines[i], flash ? RAIN_HEAD : WHITE);
            }
            return lines.Length;
        }

        private void WritePanelLine(int row, string text, string color)
        {
            Console.SetCursorPosition(PanelLeft, row);
            Console.Write(text.PadRight(PanelWidth).Pastel(color).PastelBg(BACKGROUND_GREEN));
        }

        private void WriteSettingRow(int row, string label, string value)
        {
            var gap = Math.Max(1, PanelWidth - label.Length - value.Length);
            Console.SetCursorPosition(PanelLeft, row);
            Console.Write(label.Pastel(BROWN).PastelBg(BACKGROUND_GREEN));
            Console.Write(new string(' ', gap).PastelBg(BACKGROUND_GREEN));
            Console.Write(value.Pastel(WHITE).PastelBg(BACKGROUND_GREEN));
        }

        private void DrawNewFruit()
        {
            drawnFruits.Remove(game.Head);
            foreach (var fruit in game.Find(CellType.Fruit).Where(f => !drawnFruits.Contains(f)))
            {
                Draw(fruit, RandomFruit());
            }
        }

        private string RandomFruit() => Theme.FRUITS[random.Next(Theme.FRUITS.Length)];

        private void Draw(Position position, string symbol)
        {
            if (game[position] == CellType.Fruit)
            {
                drawnFruits.Add(position);
            }

            // Cells are two characters wide
            Console.SetCursorPosition((position.X * 2) + 1, position.Y + 1);
            Console.Write(symbol.PastelBg(BOARD_BG));
        }

        private void DrawFree(Position position)
        {
            Console.SetCursorPosition((position.X * 2) + 1, position.Y + 1);
            Console.Write(FreeDot.Pastel(BOARD_DOT).PastelBg(BOARD_BG) + " ".PastelBg(BOARD_BG));
        }

        private void End(TickResult result)
        {
            var message = result switch
            {
                TickResult.HitWall => "Game is over. You just hit the wall",
                TickResult.HitSelf => "Game is over. Don't eat yourself!",
                TickResult.HitObstacle => "Game is over. You just hit an obstacle",
                _ => "You filled the whole board. You win!",
            };

            pickSound.Stop();
            Console.SetCursorPosition(0, Math.Max(settings.BoardHeight, panelBottom) + 1);
            Console.WriteLine(message.Pastel(result == TickResult.Won ? GREEN : RED).PastelBg(BACKGROUND_GREEN));
            gameOverSound.PlaySync();
        }

        private const string FreeDot = "·";
    }
}
