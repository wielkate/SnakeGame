using System.Globalization;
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
        private const int FlashTicks = 6; // the score blinks this many moves after a fruit
        private const int OverWidth = 30; // as wide as the smallest board
        private const int OverHeight = 11;
        private const int CursorFrameMilliseconds = 50;
        private const int CursorBlinkFrames = 10;
        private const int CrashMilliseconds = 1500;
        private const string CrashHead = "🔴";

        private readonly GameSettings settings;
        private readonly Random random = new Random();
        private readonly Game game;
        private readonly TurnQueue turns;
        private readonly HashSet<Position> drawnFruits = new HashSet<Position>();
        private readonly AiPlayer? ai; // only with --ai-player: the model steers instead of the arrows
        private readonly bool aiWaits; // the game stands still until the model answers
        private readonly int fallbacksBefore;
        private int scoreTop;
        private int statusRow;

        internal ConsoleGame(GameSettings settings, AiPlayer? ai = null, bool aiWaits = false)
        {
            this.ai = ai;
            this.aiWaits = aiWaits;
            fallbacksBefore = ai?.Fallbacks ?? 0;
            this.settings = settings;
            // The walls take two rows, and one column of the double-width grid
            game = new Game(settings.BoardWidth - 1, settings.BoardHeight - 2,
                settings.FruitsNumber, settings.ObstaclesNumber, random);
            turns = new TurnQueue(game.Direction);
        }

        private int PanelLeft => (settings.BoardWidth * 2) + PanelGap;

        /// <summary>The columns and rows the screen needs for these settings.</summary>
        internal static (int Columns, int Rows) RequiredSize(GameSettings settings) =>
            ((settings.BoardWidth * 2) + PanelGap + PanelWidth, Math.Max(settings.BoardHeight, 23)); // the panel with the big score is 23 rows tall

        // Light green at the top of the big score, darker towards the bottom
        private static readonly string[] ScoreGradient = { SHIMMER_BRIGHT, RAIN_HEAD, "9ddfaa", SHIMMER_SOFT, "7fbf8a", "6fae7c", GREEN };

        /// <summary>Plays one round and returns true when the player wants another one.</summary>
        internal bool Play()
        {
            Console.CursorVisible = false;
            DrawBoard();
            DrawPanel();
            var direction = game.Direction;
            var flash = 0;

            if (ai != null && !aiWaits)
            {
                // The clock starts with the model's first move, so that loading does not crash the snake
                ai.Stop();
                ai.Ask(game);
                ai.WaitForAnswerAsync().GetAwaiter().GetResult();
            }

            while (!game.IsOver)
            {
                var started = Environment.TickCount64;
                if (ai == null)
                {
                    ReadTurns();
                    direction = turns.Next(direction);
                }
                else
                {
                    direction = aiWaits ? ai.NextMoveAsync(game).GetAwaiter().GetResult() : ai.Steer(game);
                    DrawStatus();
                }
                var tail = game.Snake.Last();
                var oldHead = game.Head;
                var result = game.Tick(direction);

                if (result is TickResult.HitWall or TickResult.HitSelf or TickResult.HitObstacle)
                {
                    ai?.Stop();
                    DrawCrash();
                    return ShowGameOver(result);
                }

                if (game[tail] == CellType.Free)
                {
                    DrawFree(tail);
                }
                Draw(oldHead, Theme.Body(settings.SnakeColor));
                Draw(game.Head, Theme.Head(settings.SnakeColor));

                if (result is TickResult.AteFruit or TickResult.Won)
                {
                    pickSound.Play();
                    DrawNewFruit();
                    flash = FlashTicks;
                    DrawScore(flash);
                }
                else if (flash > 0)
                {
                    DrawScore(--flash);
                }

                if (result == TickResult.Won)
                {
                    ai?.Stop();
                    return ShowGameOver(result);
                }

                if (!aiWaits)
                {
                    ai?.Ask(game);
                }

                // The time the model took counts towards the pause between moves
                Thread.Sleep((int)Math.Max(0, Theme.Delay(settings.Speed) - (Environment.TickCount64 - started)));
            }

            return false;
        }

        /// <summary>Queues the arrows that wait. The snake makes one turn per move, so quick presses are not lost.</summary>
        private void ReadTurns()
        {
            while (Console.KeyAvailable)
            {
                Direction? turn = Console.ReadKey(true).Key switch
                {
                    ConsoleKey.LeftArrow => Direction.Left,
                    ConsoleKey.RightArrow => Direction.Right,
                    ConsoleKey.UpArrow => Direction.Up,
                    ConsoleKey.DownArrow => Direction.Down,
                    _ => null,
                };
                if (turn is { } direction)
                {
                    turns.Add(direction);
                }
            }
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
            var row = 1;
            WritePanelLine(row++, "Snake Score", MUTED);
            scoreTop = row;
            row += DrawScore(0);

            row++;
            WritePanelLine(row++, new string('─', PanelWidth), PLATE_BORDER);
            WritePanelLine(row++, "Settings", MUTED);
            foreach (var (label, value) in SettingRows())
            {
                WriteSettingRow(row++, label, value);
            }

            row++;
            statusRow = row;
            DrawStatus();
        }

        private void DrawStatus()
        {
            var missed = (ai?.Fallbacks ?? 0) - fallbacksBefore;
            var took = ai?.LastAnswerTime is { } time
                ? $" {time.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s"
                : "";
            var status = ai == null ? "Arrows Steer"
                : missed == 0 ? $"AI plays{took}"
                : $"AI{took}, {missed} no answer";
            WritePanelLine(statusRow, status, MUTED);
        }

        private (string Label, string Value)[] SettingRows() => new[]
        {
            ("Board", $"{settings.BoardWidth} x {settings.BoardHeight}"),
            ("Obstacles", settings.ObstaclesNumber.ToString()),
            ("Fruits", settings.FruitsNumber.ToString()),
            ("Snake", settings.SnakeColor.ToString()),
            ("Speed", settings.Speed.ToString()),
            ("Walls", settings.BoardColor.ToString()),
        };

        /// <summary>
        /// Draws the big score and returns how many rows it takes. Moves after a fruit, it blinks between a bright
        /// and a vivid green; at rest it is a soft green that fades towards the bottom.
        /// </summary>
        /// <param name="flash">How many moves of blinking are left, 0 for none.</param>
        private int DrawScore(int flash)
        {
            var lines = AsciiArt.Render(game.Score.ToString());
            for (var i = 0; i < lines.Length; i++)
            {
                var color = flash == 0 ? ScoreGradient[AsciiArt.GradientIndex(i, lines.Length, ScoreGradient.Length)]
                    : flash % 2 == 0 ? SHIMMER_BRIGHT : LIVE_GREEN;
                WritePanelLine(scoreTop + i, lines[i], color);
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

        /// <summary>Turns the head and what it ran into red, and holds it before the plate covers the board.</summary>
        private void DrawCrash()
        {
            gameOverSound.Play();
            Draw(game.Head, CrashHead);

            var (x, y) = (game.Head.X, game.Head.Y);
            switch (game.Direction)
            {
                case Direction.Up: y--; break;
                case Direction.Down: y++; break;
                case Direction.Left: x--; break;
                default: x++; break;
            }

            if (x < 0 || x >= game.Width)
            {
                // The side walls are one column wide
                Console.SetCursorPosition(x < 0 ? 0 : (settings.BoardWidth * 2) - 1, y + 1);
                Console.Write(" ".PastelBg(RED));
            }
            else if (y < 0 || y >= game.Height)
            {
                Console.SetCursorPosition((x * 2) + 1, y + 1);
                Console.Write("  ".PastelBg(RED));
            }
            else
            {
                var target = new Position(x, y);
                var symbol = game[target] == CellType.Obstacle ? Theme.OBSTACLE : Theme.Body(settings.SnakeColor);
                Console.SetCursorPosition((x * 2) + 1, y + 1);
                Console.Write(symbol.PastelBg(RED));
            }

            Thread.Sleep(CrashMilliseconds);
        }

        private bool ShowGameOver(TickResult result)
        {
            var won = result == TickResult.Won;
            var message = result switch
            {
                TickResult.HitWall => "You just hit the wall",
                TickResult.HitSelf => "Don't eat yourself!",
                TickResult.HitObstacle => "You just hit an obstacle",
                _ => "Board full. You win!",
            };

            pickSound.Stop();
            if (won)
            {
                gameOverSound.Play(); // a crash has started it already
            }
            var left = Math.Max(0, ((settings.BoardWidth * 2) - OverWidth) / 2);
            var top = Math.Max(0, (settings.BoardHeight - OverHeight) / 2);
            DrawGameOverPlate(left, top, won ? "YOU WIN" : "GAME OVER", message, won ? GREEN : RED);
            while (Console.KeyAvailable)
            {
                Console.ReadKey(true); // Keys pressed while crashing must not pick an option
            }

            string[] options = { "Play again ", "Quit " };
            var selected = 0;
            var cursorOn = true;
            var frame = 0;
            ConsoleKey key;
            do
            {
                DrawGameOverMenu(left, top + 7, options, selected, cursorOn);
                while (!Console.KeyAvailable)
                {
                    Thread.Sleep(CursorFrameMilliseconds);
                    if (++frame % CursorBlinkFrames == 0)
                    {
                        cursorOn = !cursorOn;
                        DrawGameOverMenu(left, top + 7, options, selected, cursorOn);
                    }
                }
                cursorOn = true;
                key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.Escape || key == ConsoleKey.Q)
                {
                    selected = 1;
                    break;
                }
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.DownArrow)
                {
                    pickSound.Play();
                    selected = Math.Clamp(selected + (key == ConsoleKey.UpArrow ? -1 : 1), 0, options.Length - 1);
                }
            }
            while (key != ConsoleKey.Enter);

            gameOverSound.Stop();
            return selected == 0;
        }

        private void DrawGameOverPlate(int left, int top, string title, string message, string messageColor)
        {
            var inner = OverWidth - 2;
            var horizontal = new string('─', inner);
            WriteAt(left, top, "┌" + horizontal + "┐", PLATE_BORDER);
            for (var row = 1; row < OverHeight - 1; row++)
            {
                WriteAt(left, top + row, "│" + new string(' ', inner) + "│", PLATE_BORDER);
            }
            WriteAt(left, top + OverHeight - 1, "└" + horizontal + "┘", PLATE_BORDER);

            WriteAt(left + 1, top + 2, CenterIn(title, inner), messageColor);
            WriteAt(left + 1, top + 4, CenterIn(message, inner), messageColor);
        }

        private void DrawGameOverMenu(int left, int top, string[] options, int selected, bool cursorOn)
        {
            var inner = OverWidth - 2;
            var blockWidth = options.Max(option => option.Length) + 3; // "> " in front and room for the cursor
            var blockLeft = (inner - blockWidth) / 2;
            for (var i = 0; i < options.Length; i++)
            {
                var isSelected = i == selected;
                var cursor = isSelected && cursorOn ? "█" : " ";
                var line = new string(' ', blockLeft) + (isSelected ? "> " : "  ") + options[i] + cursor;
                WriteAt(left + 1, top + i, line.PadRight(inner), isSelected ? GREEN : WHITE);
            }
        }

        private static string CenterIn(string text, int width)
        {
            return (new string(' ', Math.Max(0, (width - text.Length) / 2)) + text).PadRight(width);
        }

        private static void WriteAt(int column, int row, string text, string color)
        {
            Console.SetCursorPosition(column, row);
            Console.Write(text.Pastel(color).PastelBg(BACKGROUND_GREEN));
        }

        private const string FreeDot = "·";
    }
}
