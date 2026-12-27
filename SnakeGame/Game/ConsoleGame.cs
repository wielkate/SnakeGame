using System.Diagnostics;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    /// <summary>
    /// Draws a <see cref="Game"/> and feeds it the arrow keys. When the window has room for two boards, the baseline
    /// plays the same start on the second one, on the <see cref="DuelScreen"/>.
    /// </summary>
    internal class ConsoleGame
    {
        private const int PanelWidth = 26;
        private const int PanelGap = 3;
        private const int FlashTicks = 6; // the score blinks this many moves after a fruit
        private const int CrashMilliseconds = 1500;
        private const string CrashHead = "🔴";

        private readonly GameSettings settings;
        private readonly Random random = new Random();
        private readonly Game game;
        private readonly TurnQueue turns;
        private readonly HashSet<Position> drawnFruits = new HashSet<Position>();
        private readonly Game? baseline;
        private readonly DuelScreen? duel;
        private int scoreTop;
        private int keysRow;

        internal ConsoleGame(GameSettings settings, bool withBaseline)
        {
            this.settings = settings;
            // The walls take two rows, and one column of the double-width grid
            // The same seed gives both snakes the same obstacles and first fruits
            var seed = random.Next();
            game = NewGame(settings, seed);
            if (withBaseline)
            {
                baseline = NewGame(settings, seed);
                duel = new DuelScreen(settings);
            }
            turns = new TurnQueue(game.Direction);
        }

        private static Game NewGame(GameSettings settings, int seed) =>
            new Game(settings.BoardWidth - 1, settings.BoardHeight - 2,
                settings.FruitsNumber, settings.ObstaclesNumber, new Random(seed));

        private int PanelLeft => (settings.BoardWidth * 2) + PanelGap;

        /// <summary>The columns and rows the screen needs for these settings.</summary>
        internal static (int Columns, int Rows) RequiredSize(GameSettings settings) =>
            ((settings.BoardWidth * 2) + PanelGap + PanelWidth, Math.Max(settings.BoardHeight, 23)); // the panel with the big score is 23 rows tall

        // Light green at the top of the big score, darker towards the bottom
        private static readonly string[] ScoreGradient = { SHIMMER_BRIGHT, RAIN_HEAD, "9ddfaa", SHIMMER_SOFT, "7fbf8a", "6fae7c", GREEN };

        /// <summary>
        /// Plays one round and returns true when the player wants another one. It does not end with the player's
        /// snake: the baseline plays on until Enter or Q.
        /// </summary>
        internal bool Play()
        {
            Console.CursorVisible = false;
            if (duel != null)
            {
                return PlayDuel(duel, baseline!);
            }
            DrawBoard();
            DrawPanel();
            var direction = game.Direction;
            var flash = 0;
            var sinceCrash = new Stopwatch(); // runs while the crash is shown, before GAME OVER covers it
            var over = false;

            while (true)
            {
                if (!game.IsOver)
                {
                    ReadTurns();
                    direction = turns.Next(direction);
                    var tail = game.Snake.Last();
                    var oldHead = game.Head;
                    var result = game.Tick(direction);

                    if (result is TickResult.HitWall or TickResult.HitSelf or TickResult.HitObstacle)
                    {
                        DrawCrash();
                        sinceCrash.Start();
                    }
                    else
                    {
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
                            pickSound.Stop();
                            gameOverSound.Play();
                            DrawKeysAfterTheGame("You win!");
                            over = true;
                        }
                    }
                }
                else if (!over && sinceCrash.ElapsedMilliseconds >= CrashMilliseconds)
                {
                    DrawGameOver();
                    DrawScore(0);
                    DrawKeysAfterTheGame("Game over");
                    while (Console.KeyAvailable)
                    {
                        Console.ReadKey(true); // Keys pressed while crashing must not start a new game
                    }
                    over = true;
                }
                else if (over)
                {
                    while (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true).Key;
                        if (key is ConsoleKey.Enter or ConsoleKey.Q or ConsoleKey.Escape)
                        {
                            gameOverSound.Stop();
                            return key == ConsoleKey.Enter;
                        }
                    }
                }

                Thread.Sleep(Theme.Delay(settings.Speed));
            }
        }

        /// <summary>The round on two boards: the player's and the baseline's, one move each at a time.</summary>
        private bool PlayDuel(DuelScreen screen, Game other)
        {
            var direction = game.Direction;
            var flash = 0;
            var time = Stopwatch.StartNew();
            var sinceCrash = new Stopwatch();
            string? crash = null;
            var covered = false;
            var settled = false; // the player's game is over and the keys for what next count

            while (true)
            {
                if (!game.IsOver)
                {
                    ReadTurns();
                    direction = turns.Next(direction);
                    var result = game.Tick(direction);
                    flash = Math.Max(0, flash - 1);
                    crash = result switch
                    {
                        TickResult.HitWall => "✖ hit the wall",
                        TickResult.HitSelf => "✖ ate yourself",
                        TickResult.HitObstacle => "✖ hit an obstacle",
                        _ => null,
                    };
                    if (crash != null)
                    {
                        gameOverSound.Play();
                        sinceCrash.Start();
                    }
                    else if (result is TickResult.AteFruit or TickResult.Won)
                    {
                        pickSound.Play();
                        flash = FlashTicks;
                    }
                    if (result == TickResult.Won)
                    {
                        pickSound.Stop();
                        gameOverSound.Play();
                        settled = true;
                    }
                }
                else if (!settled && sinceCrash.ElapsedMilliseconds >= CrashMilliseconds)
                {
                    pickSound.Stop();
                    covered = true;
                    settled = true;
                    while (Console.KeyAvailable)
                    {
                        Console.ReadKey(true); // Keys pressed while crashing must not start a new game
                    }
                }
                else if (settled)
                {
                    while (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true).Key;
                        if (key is ConsoleKey.Enter or ConsoleKey.Q or ConsoleKey.Escape)
                        {
                            gameOverSound.Stop();
                            return key == ConsoleKey.Enter;
                        }
                    }
                }

                if (!other.IsOver)
                {
                    other.Tick(BaselinePlayer.Choose(other));
                }
                if (game.IsOver && other.IsOver)
                {
                    time.Stop();
                }

                var mine = new DuelSide("You", game, crash ?? (game.IsOver ? "★ you win" : "● playing"),
                    Alive: crash == null, covered, flash);
                var theirs = new DuelSide("Baseline", other, other.IsOver ? "■ done" : "● slithering",
                    Alive: true, Covered: false);
                var info = new DuelInfo(
                    new[] { ("SNAKE DUEL", RAIN_HEAD), (BenchScreen.Clock(time.Elapsed), WHITE), ("vs", MUTED) },
                    SettingRows().Select(row => $"{row.Label} {row.Value}").ToArray(),
                    settled ? "Enter again    Q quits" : "Arrows steer");
                screen.Draw(mine, theirs, info);

                Thread.Sleep(Theme.Delay(settings.Speed));
            }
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
            if (baseline == null)
            {
                WritePanelLine(0, "Widen for baseline", MUTED);
            }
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
            keysRow = row;
            WritePanelLine(keysRow, "Arrows Steer", MUTED);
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

        /// <summary>Turns the head and what it ran into red, before GAME OVER covers the board.</summary>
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

        }

        /// <summary>The same cover as a failed board of the benchmark, inside the walls.</summary>
        private void DrawGameOver()
        {
            pickSound.Stop();
            var rows = GameOverArt.Cover(game.Width * 2, game.Height);
            for (var row = 0; row < rows.Length; row++)
            {
                Console.SetCursorPosition(1, row + 1);
                Console.Write(rows[row]);
            }
        }

        private void DrawKeysAfterTheGame(string title)
        {
            WritePanelLine(0, title, WHITE);
            WritePanelLine(keysRow, "Enter again   Q quits", MUTED);
        }

        private const string FreeDot = "·";
    }
}
