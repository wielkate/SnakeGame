using System;
using System.Linq;
using Spectre.Console;
using SnakeGame.Core;
using static SnakeGame.Enum;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    internal class CustomTab
    {
        private static readonly Row[] rows = { Row.BoardHeight, Row.BoardWidth, Row.FruitNumber, Row.Obstacles, Row.Speed, Row.Board, Row.Snake };
        private static readonly string[] speed = System.Enum.GetNames<Speed>();
        private static readonly string[] board = System.Enum.GetNames<BoardStyle>();
        private static readonly string[] snakeColor = System.Enum.GetNames<SnakeColor>();
        private const int MAX_HEIGHT = 30; // 6 rows of 5 lines each
        private static GameSettings settings = new GameSettings();
        private static int selectedRowIndex = 0;

        internal static GameSettings Tab()
        {
            Console.Clear();
            // Cap the height, otherwise the layout stretches to fill the whole window
            var windowHeight = AnsiConsole.Profile.Height;
            AnsiConsole.Profile.Height = Math.Min(MAX_HEIGHT, windowHeight - 1);
            var layout = CreateLayout();
            AnsiConsole.Write(layout);
            Console.SetCursorPosition(0, 0);

            var key = Console.ReadKey(true).Key;
            AnsiConsole.Live(layout).Start(ctx =>
            {
                while (key != ConsoleKey.Enter)
                {
                    if (key == ConsoleKey.R)
                    {
                        DiscardChanges(layout);
                    }

                    pickSound.PlaySync();
                    selectedRowIndex = SelectRow(key);
                    var selectedRow = rows[selectedRowIndex];
                    var updatedPanel = GetUpdatedPanel(selectedRow);

                    layout[selectedRow.ToString()].Update(updatedPanel);
                    ctx.Refresh();

                    key = Console.ReadKey(true).Key;
                    updatedPanel.BorderColor(Color.LightGoldenrod3);
                };
            });

            AnsiConsole.Profile.Height = windowHeight;
            selectSound.PlaySync();
            AnsiConsole.Clear();
            return settings;
        }

        private static void DiscardChanges(Layout layout)
        {
            settings = new GameSettings();
            foreach (var row in rows)
            {
                var updatedPanel = GetUpdatedPanel(row).BorderColor(Color.LightGoldenrod3);
                layout[row.ToString()].Update(updatedPanel);
            }
        }

        private static Panel GetUpdatedPanel(Row layoutName)
        {
            switch (layoutName)
            {
                case Row.BoardHeight:
                    return GetBoarderHeightPanel().BorderColor(Color.Green4);
                case Row.BoardWidth:
                    return GetBoardWidthPanel().BorderColor(Color.Green4);
                case Row.FruitNumber:
                    return GetFruitNumberPanel().BorderColor(Color.Green4);
                case Row.Obstacles:
                    return GetObstaclesPanel().BorderColor(Color.Green4);
                case Row.Speed:
                    return GetSpeedPanel().BorderColor(Color.Green4);
                case Row.Board:
                    return GetBoardPanel().BorderColor(Color.Green4);
                case Row.Snake:
                    return GetSnakeColorPanel().BorderColor(Color.Green4);
            };
            return null;
        }

        private static int SelectRow(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.UpArrow when selectedRowIndex != 0:
                    return --selectedRowIndex;
                case ConsoleKey.DownArrow when selectedRowIndex != rows.Length - 1:
                    return ++selectedRowIndex;
                case ConsoleKey.LeftArrow:
                    ChangeValue(-1);
                    return selectedRowIndex;
                case ConsoleKey.RightArrow:
                    ChangeValue(1);
                    return selectedRowIndex;
            };
            return selectedRowIndex;
        }

        private static void ChangeValue(int step)
        {
            // Normalize() keeps numbers within their limits
            settings = (rows[selectedRowIndex] switch
            {
                Row.BoardHeight => settings with { BoardHeight = settings.BoardHeight + step },
                Row.BoardWidth => settings with { BoardWidth = settings.BoardWidth + step },
                Row.FruitNumber => settings with { FruitsNumber = settings.FruitsNumber + step },
                Row.Obstacles => settings with { ObstaclesNumber = settings.ObstaclesNumber + step },
                Row.Speed => settings with { Speed = Move(settings.Speed, step) },
                Row.Board => settings with { BoardColor = Move(settings.BoardColor, step) },
                Row.Snake => settings with { SnakeColor = Move(settings.SnakeColor, step) },
                _ => settings,
            }).Normalize();
        }

        // Stays on the first or last option instead of leaving the list
        private static T Move<T>(T value, int step) where T : struct, System.Enum
        {
            var next = (T)(object)((int)(object)value + step);
            return System.Enum.IsDefined(next) ? next : value;
        }

        private static Layout CreateLayout()
        {
            var layout = new Layout().SplitColumns(
                new Layout().SplitRows(
                    new Layout(Row.BoardHeight.ToString()),
                    new Layout(Row.BoardWidth.ToString()),
                    new Layout().SplitColumns( // side by side to fit the window height
                        new Layout(Row.FruitNumber.ToString()),
                        new Layout(Row.Obstacles.ToString())
                    ),
                    new Layout(Row.Speed.ToString()),
                    new Layout(Row.Board.ToString()),
                    new Layout(Row.Snake.ToString())
                    ),
                new Layout(Row.Info.ToString())
                );

            var boardDim = string.Concat(Enumerable.Repeat(Theme.Board(BoardStyle.Dim), 5));
            var boardNormal = string.Concat(Enumerable.Repeat(Theme.Board(BoardStyle.Normal), 5));
            var boardBright = string.Concat(Enumerable.Repeat(Theme.Board(BoardStyle.Bright), 5));
            var table = new Table()
                    .AddColumns("", "[bold mistyrose1]Snake[/]", "", "[bold mistyrose1]Board[/]")
                    .AddEmptyRow()
                    .AddRow("[mediumpurple2]Violet[/]", $"{Theme.Head(SnakeColor.Violet)}{Theme.Body(SnakeColor.Violet)}{Theme.Body(SnakeColor.Violet)}", "[mistyrose1]Bright[/]", $"{boardBright}")
                    .AddRow("[green4]Green[/]", $"{Theme.Head(SnakeColor.Green)}{Theme.Body(SnakeColor.Green)}{Theme.Body(SnakeColor.Green)}", "[mistyrose1]Normal[/]", $"{boardNormal}")
                    .AddRow("[white]White[/]", $"{Theme.Head(SnakeColor.White)}{Theme.Body(SnakeColor.White)}{Theme.Body(SnakeColor.White)}", "[mistyrose1]Dim[/]", $"{boardDim}")
                    .AddEmptyRow()
                    .Expand()
                    .NoBorder();

            var infoText = $@"
[mistyrose1]Here’s a quick guide to help you customize your game for the best experience:

Use the [invert] UP [/] and [invert] DOWN [/] arrows to navigate through the settings.
Use the [invert] LEFT [/] and [invert] RIGHT [/] arrows to adjust each parameter.
Press [invert] R [/] to discard changes.
Press [invert] ENTER [/] to confirm your selections.

Adjust speed to match your skill level.


[deeppink1_1]Note:[/] Numerical settings have [underline]limits[/] to maintain optimal gameplay[/].
";

            var infoPanel = GetPanel(new Markup(infoText), table);
            var boarderHeightPanel = GetBoarderHeightPanel();
            var boarderWidthPanel = GetBoardWidthPanel();
            var fruitNumberPanel = GetFruitNumberPanel();
            var speedPanel = GetSpeedPanel();
            var boarderPanel = GetBoardPanel();
            var snakePanel = GetSnakeColorPanel();

            layout[Row.Info.ToString()].Update(infoPanel);
            layout[Row.BoardHeight.ToString()].Update(boarderHeightPanel);
            layout[Row.BoardWidth.ToString()].Update(boarderWidthPanel);
            layout[Row.FruitNumber.ToString()].Update(fruitNumberPanel);
            layout[Row.Obstacles.ToString()].Update(GetObstaclesPanel());
            layout[Row.Speed.ToString()].Update(speedPanel);
            layout[Row.Board.ToString()].Update(boarderPanel);
            layout[Row.Snake.ToString()].Update(snakePanel);

            return layout;
        }

        private static Panel GetSnakeColorPanel()
        {
            return GetPanel("Snake color", getColoredText((int)settings.SnakeColor, snakeColor));
        }

        private static Panel GetBoardPanel()
        {
            return GetPanel("Board", getColoredText((int)settings.BoardColor, board));
        }

        private static Panel GetSpeedPanel()
        {
            return GetPanel("Speed", getColoredText((int)settings.Speed, speed));
        }

        private static string getColoredText(int selectedIndex, string[] array)
        {
            var text = "\n";
            for (int i = 0; i < array.Length; i++)
            {
                var textColor = (i == selectedIndex) ? Color.DarkOrange3.ToMarkup() : "";
                text += $"[{textColor}]{array[i]}[/]       ";
            }

            return text.TrimEnd();
        }

        private static Panel GetFruitNumberPanel()
        {
            return GetPanel("Fruit number", $"\n- {settings.FruitsNumber,2} +");
        }

        private static Panel GetObstaclesPanel()
        {
            return GetPanel("Obstacles", $"\n- {settings.ObstaclesNumber,2} +");
        }

        private static Panel GetBoardWidthPanel()
        {
            return GetPanel("Board width", $"\n- {settings.BoardWidth} +");
        }

        private static Panel GetBoarderHeightPanel()
        {
            return GetPanel("Board height", $"\n- {settings.BoardHeight} +");
        }

        private static Panel GetPanel(string name = "", string text = "")
        {
            return new Panel(new Markup(text).Centered())
                .Header(name)
                .BorderColor(Color.LightGoldenrod3)
                .Expand()
                .RoundedBorder();
        }

        private static Panel GetPanel(Markup first, Table table)
        {
            return new Panel(new Rows(first, table))
                .BorderColor(Color.LightGoldenrod3)
                .Expand()
                .Padding(2, 0, 2, 0)
                .RoundedBorder();
        }
    }
}
