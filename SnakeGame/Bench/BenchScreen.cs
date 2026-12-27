using System.Text;
using SnakeGame.Core;
using static SnakeGame.Colors;

namespace SnakeGame;

/// <summary>Two boards with a scoreboard between them. A snake that failed gets red walls and GAME OVER over its board.</summary>
internal sealed class BenchScreen(GameSettings settings, string[] players)
{
    private const int CenterWidth = 24;
    private const int Gap = 2;
    private const int PlateWidth = 24; // even, so it covers whole cells

    private string[] drawn = Array.Empty<string>();
    private int? baseline;

    /// <summary>What to press to go on, shown above how to quit.</summary>
    internal string? Hint { get; set; }

    /// <summary>What the baseline scored on the board of the game now shown.</summary>
    internal void ShowBaseline(int fruits) => baseline = fruits;

    /// <summary>The columns and rows the screen needs for these settings.</summary>
    internal static (int Columns, int Rows) RequiredSize(GameSettings settings) =>
        ((settings.BoardWidth * 4) + CenterWidth + (Gap * 2), settings.BoardHeight + 1);

    /// <summary>Writes the rows that changed since the last call.</summary>
    internal void Draw(int game, int games, TimeSpan time, BenchSnake[] snakes, (int Left, int Right) wins)
    {
        var rows = Frame(game, games, time, snakes, wins);
        var changed = new StringBuilder();
        for (var row = 0; row < rows.Length; row++)
        {
            if (drawn.Length != rows.Length || drawn[row] != rows[row])
            {
                changed.Append($"\u001b[{row + 1};1H").Append(rows[row]);
            }
        }
        drawn = rows;
        Console.Write(changed);
    }

    internal string[] Frame(int game, int games, TimeSpan time, BenchSnake[] snakes, (int Left, int Right) wins)
    {
        var left = Board(players[0], snakes[0]);
        var right = Board(players[1], snakes[1]);
        var center = Scoreboard(game, games, time, snakes, wins);
        var gap = Paint(new string(' ', Gap), WHITE);

        return left.Select((row, i) => row + gap + (i < center.Count ? center[i] : Paint(new string(' ', CenterWidth), WHITE)) + gap + right[i]).ToArray();
    }

    internal static string Clock(TimeSpan time) => $"{(int)time.TotalMinutes:00}:{time.Seconds:00}.{time.Milliseconds / 100}";

    private List<string> Scoreboard(int game, int games, TimeSpan time, BenchSnake[] snakes, (int Left, int Right) wins)
    {
        var rows = new List<string>
        {
            Paint(Center($"Game {game} / {games}", CenterWidth), BROWN),
            Paint(Center(Clock(time), CenterWidth), WHITE),
            Paint(new string('─', CenterWidth), PLATE_BORDER),
            Metric(Short(players[0]), "", Short(players[1]), BROWN),
        };
        void Add(string label, Func<BenchSnake, string> value) => rows.Add(Metric(value(snakes[0]), label, value(snakes[1]), WHITE));

        Add("fruits", s => s.Game.Score.ToString());
        Add("time", s => Clock(s.End == null ? time : s.Time));
        rows.Add(Metric(P95(0), "p95 ms", P95(1), WHITE));
        Add("invalid", s => s.Invalid.ToString());
        rows.Add(Metric(wins.Left.ToString(), "wins", wins.Right.ToString(), WHITE));
        rows.Add(Paint(new string('─', CenterWidth), PLATE_BORDER));
        if (baseline is { } target)
        {
            rows.Add(Paint(Center($"baseline: {target} fruits", CenterWidth), WHITE));
        }
        if (Hint != null)
        {
            rows.Add(Paint(Center(Hint, CenterWidth), LIVE_GREEN));
        }
        rows.Add(Paint(Center("Q quits", CenterWidth), MUTED));
        return rows;

        string P95(int side) => BenchRunner.IsModel(players[side])
            ? snakes[side].P95Latency.TotalMilliseconds.ToString("0")
            : "-";
    }

    /// <summary>The model's name without its tag, short enough for a column of the scoreboard.</summary>
    private static string Short(string model)
    {
        var name = model[(model.LastIndexOf('/') + 1)..].Split(':')[0];
        return name.Length > 8 ? name[..8] : name;
    }

    private static string Metric(string left, string label, string right, string color) =>
        Paint(Center(left, 8), color) + Paint(Center(label, CenterWidth - 16), BROWN) + Paint(Center(right, 8), color);

    /// <summary>The name of the model and, under it, its board: BoardWidth * 2 columns wide.</summary>
    private List<string> Board(string model, BenchSnake snake)
    {
        var game = snake.Game;
        var width = settings.BoardWidth * 2;
        var failed = snake.End is not null and not EndReason.Won;
        var wallColor = failed ? RED : Theme.WallColor(settings.BoardColor);
        var wall = Theme.Board(settings.BoardColor);

        var status = snake.End switch { null => "ALIVE", EndReason.Won => "WON", _ => "FAILED" };
        var name = model.Length > width - 8 ? model[..(width - 8)] : model;
        var rows = new List<string>
        {
            Paint(name.PadRight(width - status.Length), WHITE) + Paint(status, failed ? RED : LIVE_GREEN),
            Paint(string.Concat(Enumerable.Repeat(wall, width)), wallColor, WALL_BG),
        };

        if (failed)
        {
            var side = Paint(wall, wallColor, WALL_BG);
            rows.AddRange(GameOverArt.Cover(game.Width * 2, game.Height).Select(row => side + row + side));
            rows.Add(Paint(string.Concat(Enumerable.Repeat(wall, width)), wallColor, WALL_BG));
            return rows;
        }

        var cells = Cells(snake);
        var plate = snake.End == EndReason.Won ? WinPlate(snake) : new List<(string, string)>();
        var plateTop = (game.Height - plate.Count) / 2;
        var plateLeft = (game.Width - (PlateWidth / 2)) / 2; // in cells
        for (var y = 0; y < game.Height; y++)
        {
            var row = new StringBuilder(Paint(wall, wallColor, WALL_BG));
            for (var x = 0; x < game.Width; x++)
            {
                if (y >= plateTop && y < plateTop + plate.Count && x == plateLeft)
                {
                    var (text, color) = plate[y - plateTop];
                    row.Append(Paint(text, color));
                    x += (PlateWidth / 2) - 1;
                    continue;
                }
                row.Append(cells[x, y]);
            }
            rows.Add(row.Append(Paint(wall, wallColor, WALL_BG)).ToString());
        }

        rows.Add(Paint(string.Concat(Enumerable.Repeat(wall, width)), wallColor, WALL_BG));
        return rows;
    }

    private string[,] Cells(BenchSnake snake)
    {
        var game = snake.Game;
        var cells = new string[game.Width, game.Height];
        for (var x = 0; x < game.Width; x++)
        {
            for (var y = 0; y < game.Height; y++)
            {
                cells[x, y] = game[new Position(x, y)] switch
                {
                    CellType.Obstacle => Paint(Theme.OBSTACLE, WHITE, BOARD_BG),
                    // The fruit depends on the cell alone, so the same board looks the same on both sides
                    CellType.Fruit => Paint(Theme.FRUITS[((x * 7) + (y * 13)) % Theme.FRUITS.Length], WHITE, BOARD_BG),
                    CellType.Snake => Paint(Theme.Body(settings.SnakeColor), WHITE, BOARD_BG),
                    _ => Paint("· ", BOARD_DOT, BOARD_BG),
                };
            }
        }

        cells[game.Head.X, game.Head.Y] = Paint(Theme.Head(settings.SnakeColor), WHITE, BOARD_BG);
        return cells;
    }

    private static List<(string Text, string Color)> WinPlate(BenchSnake snake)
    {
        var inner = PlateWidth - 2;
        return new List<(string, string)>
        {
            ("┌" + new string('─', inner) + "┐", LIVE_GREEN),
            ("│" + Center("YOU WIN", inner) + "│", LIVE_GREEN),
            ("│" + Center("Board full", inner) + "│", LIVE_GREEN),
            ("│" + Center($"fruits {snake.Game.Score}, {Clock(snake.Time)}", inner) + "│", LIVE_GREEN),
            ("└" + new string('─', inner) + "┘", LIVE_GREEN),
        };
    }

    private static string Center(string text, int width) =>
        (new string(' ', Math.Max(0, (width - text.Length) / 2)) + text).PadRight(width);

    private static string Paint(string text, string color, string background = BACKGROUND_GREEN) =>
        text.Pastel(color).PastelBg(background);
}
