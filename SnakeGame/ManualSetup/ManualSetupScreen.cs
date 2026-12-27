#nullable disable
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    /// <summary>Settings on the left and a live board on the right that follows every change.</summary>
    internal class ManualSetupScreen
    {
        private const int Gap = 2;
        private const int FooterRows = 2; // a blank line and the key hints
        private const int HeaderRows = 2; // the title and a blank line
        private const int RowHeight = 3;
        private const int PollMilliseconds = 10;

        private static readonly Setting[] rows = System.Enum.GetValues<Setting>();
        private static GameSettings settings = new GameSettings();
        private static int selectedRowIndex = 0;

        // A fixed height and at most 100 columns, so there is space around the menu in a bigger window
        private readonly int listWidth;
        private readonly int previewWidth;
        private readonly int left;
        private readonly int top;
        private BoardPreview preview;

        private enum Setting { Height, Width, Fruit, Obstacles, Speed, Board, Snake }

        private readonly string escape;
        private readonly string enter;

        private ManualSetupScreen(string escape, string enter)
        {
            this.escape = escape;
            this.enter = enter;
            var roomy = Console.WindowWidth >= 110;
            listWidth = roomy ? 44 : 36;
            previewWidth = roomy ? 54 : 42;
            left = Math.Max(0, (Console.WindowWidth - ScreenWidth) / 2);
            top = Math.Max(0, (Console.WindowHeight - HeaderRows - BoxHeight - FooterRows) / 2) + HeaderRows;
        }

        private static int BoxHeight => (rows.Length * RowHeight) + 1; // one blank line between the groups

        private int ScreenWidth => listWidth + Gap + previewWidth;

        private int PreviewLeft => left + listWidth + Gap;

        /// <param name="escape">What Esc does, for the key hints.</param>
        /// <param name="enter">What Enter does, for the key hints.</param>
        internal static GameSettings Show(GameSettings defaults, string escape = "next mode", string enter = "play")
        {
            settings = defaults.Normalize();
            selectedRowIndex = 0;
            // Esc leaves without settings
            if (!new ManualSetupScreen(escape, enter).Run())
            {
                return null;
            }
            selectSound.PlaySync();
            return settings;
        }

        /// <summary>True to play with the settings, false to go back to the menu.</summary>
        private bool Run()
        {
            // The menu's rain (or the chat) is still on the screen, so start from a clear background
            Terminal.Clear(BACKGROUND_GREEN);
            preview = new BoardPreview(settings);
            DrawFrame();
            DrawRows();
            DrawPreview();

            var lastStep = Environment.TickCount64;
            while (true)
            {
                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.Enter)
                    {
                        return true;
                    }
                    if (key == ConsoleKey.Escape)
                    {
                        return false;
                    }
                    HandleKey(key);
                }
                else if (Environment.TickCount64 - lastStep >= Theme.Delay(settings.Speed))
                {
                    lastStep = Environment.TickCount64;
                    preview.Step();
                    DrawBoard();
                }
                else
                {
                    Thread.Sleep(PollMilliseconds);
                }
            }
        }

        private void HandleKey(ConsoleKey key)
        {
            var before = settings;
            switch (key)
            {
                case ConsoleKey.UpArrow:
                    selectedRowIndex = Math.Max(0, selectedRowIndex - 1);
                    break;
                case ConsoleKey.DownArrow:
                    selectedRowIndex = Math.Min(rows.Length - 1, selectedRowIndex + 1);
                    break;
                case ConsoleKey.LeftArrow:
                    ChangeValue(-1);
                    break;
                case ConsoleKey.RightArrow:
                    ChangeValue(1);
                    break;
                default:
                    return;
            }

            pickSound.Play();
            // Speed and colors keep the same board, only its size and content need a new one
            if (before.BoardHeight != settings.BoardHeight || before.BoardWidth != settings.BoardWidth
                || before.FruitsNumber != settings.FruitsNumber || before.ObstaclesNumber != settings.ObstaclesNumber)
            {
                preview = new BoardPreview(settings);
            }
            DrawRows();
            DrawPreview();
        }

        private static void ChangeValue(int step)
        {
            // Normalize() keeps numbers within their limits
            settings = (rows[selectedRowIndex] switch
            {
                Setting.Height => settings with { BoardHeight = settings.BoardHeight + step },
                Setting.Width => settings with { BoardWidth = settings.BoardWidth + step },
                Setting.Fruit => settings with { FruitsNumber = settings.FruitsNumber + step },
                Setting.Obstacles => settings with { ObstaclesNumber = settings.ObstaclesNumber + step },
                Setting.Speed => settings with { Speed = Move(settings.Speed, step) },
                Setting.Board => settings with { BoardColor = Move(settings.BoardColor, step) },
                Setting.Snake => settings with { SnakeColor = Move(settings.SnakeColor, step) },
                _ => settings,
            }).Normalize();
        }

        // Stays on the first or last option instead of leaving the list
        private static T Move<T>(T value, int step) where T : struct, System.Enum
        {
            var next = (T)System.Enum.ToObject(typeof(T), Convert.ToInt32(value) + step);
            return System.Enum.IsDefined(next) ? next : value;
        }

        /// <summary>Draws everything that never changes.</summary>
        private void DrawFrame()
        {
            Write(left, top - HeaderRows, Text("SNAKE", RAIN_HEAD) + Text("  Manual setup", BROWN));
            DrawBox(PreviewLeft, top, previewWidth, BoxHeight, PLATE_BORDER, BACKGROUND_GREEN);

            Write(left, top + BoxHeight + 1,
                Text("↑↓", RAIN_HEAD) + Text(" choose   ", GREY) +
                Text("←→", RAIN_HEAD) + Text(" change   ", GREY) +
                Text("Esc", RAIN_HEAD) + Text($" {escape}   ", GREY) +
                Text("Enter", RAIN_HEAD) + Text($" {enter}", GREY));
        }

        private void DrawRows()
        {
            for (var i = 0; i < rows.Length; i++)
            {
                var selected = i == selectedRowIndex;
                var background = selected ? BAR_EMPTY : BACKGROUND_GREEN;
                // A blank line separates the board's content from its look and pace
                var y = top + (i * RowHeight) + (rows[i] >= Setting.Speed ? 1 : 0);
                var middle = y + 1;
                DrawBox(left, y, listWidth, RowHeight, selected ? GREEN : PLATE_BORDER, background);

                var label = (selected ? "> " : "  ") + rows[i];
                Write(left + 2, middle, label.Pastel(selected ? WHITE : BROWN).PastelBg(background));

                var (value, length) = Value(rows[i], background);
                Write(left + listWidth - 2 - length, middle, value);
            }
        }

        /// <summary>The right side of a row, and how many columns it takes.</summary>
        private static (string Text, int Length) Value(Setting setting, string background)
        {
            return setting switch
            {
                Setting.Height => Number(settings.BoardHeight, background),
                Setting.Width => Number(settings.BoardWidth, background),
                Setting.Fruit => Number(settings.FruitsNumber, background),
                Setting.Obstacles => Number(settings.ObstaclesNumber, background),
                Setting.Speed => Options(new[] { "Slow", "Med", "Fast" }, (int)settings.Speed, background),
                Setting.Board => Options(new[] { "Dim", "Norm", "Bright" }, (int)settings.BoardColor, background),
                _ => Swatches(background),
            };
        }

        private static (string, int) Number(int number, string background)
        {
            var value = $" {number,2} ";
            var text = "<".Pastel(GREY).PastelBg(background)
                + value.Pastel(WHITE).PastelBg(background)
                + ">".Pastel(GREY).PastelBg(background);
            return (text, value.Length + 2);
        }

        private static (string, int) Options(string[] options, int selected, string background)
        {
            var parts = options.Select((option, i) => i == selected
                ? $"[{option}]".Pastel(WHITE).PastelBg(PLATE_BORDER)
                : $" {option} ".Pastel(GREY).PastelBg(background));
            return (string.Concat(parts), options.Sum(option => option.Length + 2));
        }

        private static (string, int) Swatches(string background)
        {
            var colors = System.Enum.GetValues<SnakeColor>();
            var parts = colors.Select(color =>
            {
                var selected = color == settings.SnakeColor;
                return (selected ? "[" : " ").Pastel(WHITE).PastelBg(background)
                    + "●".Pastel(Theme.PixelBody(color)).PastelBg(background)
                    + (selected ? "]" : " ").Pastel(WHITE).PastelBg(background);
            });
            return (string.Concat(parts), colors.Length * 3);
        }

        private void DrawPreview()
        {
            DrawBoard();
            var speed = settings.Speed.ToString().ToLower();
            var board = settings.BoardColor.ToString().ToLower();
            var hint = settings.Speed switch
            {
                Speed.Slow => "Slow: time to think.",
                Speed.Medium => "Medium: a fair pace.",
                _ => "Fast: for steady hands.",
            };

            // The text sits on the dark soil of the scene, so it reads the same in every one of them
            var soil = Backdrop.Soil(settings);
            WriteCentered(top + BoxHeight - 4, string.Empty, GREY, soil);
            WriteCentered(top + BoxHeight - 3, $"{settings.BoardWidth} × {settings.BoardHeight}, {speed}, {board} board", BROWN, soil);
            WriteCentered(top + BoxHeight - 2, hint, GREY, soil);
        }

        // The board takes the preview box without its borders, the two text lines and a blank one
        private void DrawBoard() => preview.Draw(PreviewLeft + 1, top + 1, previewWidth - 2, BoxHeight - 5, settings);

        private void WriteCentered(int row, string text, string color, string background)
        {
            var inner = previewWidth - 2;
            var line = (new string(' ', (inner - text.Length) / 2) + text).PadRight(inner);
            Write(PreviewLeft + 1, row, line.Pastel(color).PastelBg(background));
        }

        private static void DrawBox(int x, int y, int width, int height, string border, string background)
        {
            var horizontal = new string('─', width - 2);
            Write(x, y, ("┌" + horizontal + "┐").Pastel(border).PastelBg(background));
            for (var row = 1; row < height - 1; row++)
            {
                Write(x, y + row, ("│" + new string(' ', width - 2) + "│").Pastel(border).PastelBg(background));
            }
            Write(x, y + height - 1, ("└" + horizontal + "┘").Pastel(border).PastelBg(background));
        }

        private static string Text(string text, string color) => text.Pastel(color).PastelBg(BACKGROUND_GREEN);

        private static void Write(int column, int row, string text)
        {
            // A window that is too small cuts the screen off instead of crashing
            if (column < Console.BufferWidth && row < Console.BufferHeight)
            {
                Console.SetCursorPosition(column, row);
                Console.Write(text);
            }
        }
    }
}
