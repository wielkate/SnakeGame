using System.Drawing;
using System.Text;
using SnakeGame.Core;
using static SnakeGame.Colors;

namespace SnakeGame;

/// <summary>One player's half of the duel screen.</summary>
/// <param name="Alive">False once the snake has crashed or stalled: its frame and walls turn red.</param>
/// <param name="Covered">GAME OVER lies over the board.</param>
/// <param name="Stats">What stands under this board, or nothing.</param>
internal sealed record DuelSide(string Name, Game Game, string Status, bool Alive, bool Covered, int Flash = 0, params string[] Stats);

/// <summary>What the two sides share.</summary>
/// <param name="Center">Lines between the scores, the first one the title.</param>
/// <param name="Shared">One list under both boards, instead of the sides' own.</param>
internal sealed record DuelInfo((string Text, string Color)[] Center, string[] Shared, string Keys);

/// <summary>
/// Two boards side by side, a big score over each, and the menu's rain in the room around them.
/// In a window too low for the big scores, they are written on one line.
/// </summary>
internal sealed class DuelScreen(GameSettings settings)
{
    private const int Gap = 10;
    private const int ScoreRows = 8;

    // Light green at the top of a big score, darker towards the bottom
    private static readonly string[] ScoreGradient = { SHIMMER_BRIGHT, RAIN_HEAD, "9ddfaa", SHIMMER_SOFT, "7fbf8a", "6fae7c", GREEN };

    private string[] drawn = Array.Empty<string>();
    private Rain? rain;
    private int left;
    private int top;
    private bool big = true;

    private int BoardColumns => settings.BoardWidth * 2;
    private int FrameColumns => BoardColumns + 2;
    private int Columns => (FrameColumns * 2) + Gap;

    /// <summary>The smallest window the screen fits in.</summary>
    internal static (int Columns, int Rows) RequiredSize(GameSettings settings) =>
        ((settings.BoardWidth * 4) + 4 + Gap, settings.BoardHeight + 6);

    /// <summary>Writes the rows that changed since the last call, and lets the rain fall around them.</summary>
    internal void Draw(DuelSide first, DuelSide second, DuelInfo info)
    {
        if (rain == null)
        {
            var (width, height) = (Console.WindowWidth, Console.WindowHeight);
            big = height >= settings.BoardHeight + 6 + ScoreRows + 1;
            var rows = Frame(first, second, info).Length;
            left = Math.Max(0, (width - Columns) / 2);
            top = Math.Max(0, (height - rows) / 2);
            Terminal.Clear(BACKGROUND_GREEN);
            // The rain stays off the plate, so the two never write over each other
            rain = new Rain(width, height, new Rectangle(left - 1, top, Columns + 2, rows));
            rain.Prime();
        }

        var frame = Frame(first, second, info);
        var changed = new StringBuilder();
        for (var row = 0; row < frame.Length; row++)
        {
            if (drawn.Length != frame.Length || drawn[row] != frame[row])
            {
                changed.Append($"\u001b[{top + row + 1};{left + 1}H").Append(frame[row]);
            }
        }
        drawn = frame;
        Console.Write(changed);
        rain.Step();
    }

    internal string[] Frame(DuelSide first, DuelSide second, DuelInfo info)
    {
        var sides = new[] { first, second };
        var header = big ? BigHeader(sides, info) : SmallHeader(sides, info);
        var boards = sides.Select(Board).ToArray();

        var rows = new List<string>(header.Select(line => line.Render(Columns)));
        rows.AddRange(boards[0].Select((row, i) => row + Paint(new string(' ', Gap), WHITE) + boards[1][i]));

        var under = new Line();
        if (info.Shared.Length > 0)
        {
            under.Center(Columns / 2, Join(info.Shared, Columns), BROWN);
        }
        else
        {
            for (var side = 0; side < 2; side++)
            {
                under.Center(Middle(side), Join(sides[side].Stats, FrameColumns), BROWN);
            }
        }
        var keys = new Line();
        keys.Center(Columns / 2, info.Keys, MUTED);
        rows.Add(under.Render(Columns));
        rows.Add(keys.Render(Columns));
        return rows.ToArray();
    }

    private int Middle(int side) => (side * (FrameColumns + Gap)) + (FrameColumns / 2);

    /// <summary>As far apart as fits.</summary>
    private static string Join(string[] parts, int width)
    {
        var wide = string.Join("    ", parts);
        return wide.Length <= width ? wide : string.Join("  ", parts);
    }

    private Line[] BigHeader(DuelSide[] sides, DuelInfo info)
    {
        var lines = Enumerable.Range(0, ScoreRows + 3).Select(_ => new Line()).ToArray();
        for (var side = 0; side < 2; side++)
        {
            var player = sides[side];
            lines[0].Center(Middle(side), Chip(player.Name), BACKGROUND_GREEN, side == 0 ? GREEN : BROWN);

            var art = AsciiArt.Render(player.Game.Score.ToString()).Where(row => row.Length > 0).Take(ScoreRows).ToArray();
            for (var i = 0; i < art.Length; i++)
            {
                lines[i + 2].Center(Middle(side), art[i], ScoreColor(player.Flash, i, art.Length));
            }
            lines[^1].Center(Middle(side), player.Status, player.Alive ? LIVE_GREEN : RED);
        }

        // The title on top, the rest spread over every other row
        for (var i = 0; i < info.Center.Length && i * 2 < lines.Length; i++)
        {
            lines[i * 2].Center(Columns / 2, info.Center[i].Text, info.Center[i].Color);
        }
        return lines;
    }

    private Line[] SmallHeader(DuelSide[] sides, DuelInfo info)
    {
        var lines = new[] { new Line(), new Line() };
        for (var side = 0; side < 2; side++)
        {
            var player = sides[side];
            lines[0].Center(Middle(side), Chip($"{player.Name}  {player.Game.Score}"), BACKGROUND_GREEN, side == 0 ? GREEN : BROWN);
            lines[1].Center(Middle(side), player.Status, player.Alive ? LIVE_GREEN : RED);
        }
        for (var i = 0; i < info.Center.Length && i < lines.Length; i++)
        {
            lines[i].Center(Columns / 2, info.Center[i].Text, info.Center[i].Color);
        }
        return lines;
    }

    private string Chip(string name)
    {
        var text = name.ToUpperInvariant();
        return $"  {text[..Math.Min(text.Length, FrameColumns - 4)]}  ";
    }

    private static string ScoreColor(int flash, int row, int rows) =>
        flash == 0 ? ScoreGradient[AsciiArt.GradientIndex(row, rows, ScoreGradient.Length)]
            : flash % 2 == 0 ? SHIMMER_BRIGHT : LIVE_GREEN;

    /// <summary>The board with its walls, in a double frame: BoardHeight + 2 rows.</summary>
    private string[] Board(DuelSide side)
    {
        var game = side.Game;
        var frame = side.Alive ? GREEN : RED;
        var wallColor = side.Alive ? Theme.WallColor(settings.BoardColor) : RED;
        var wall = Theme.Board(settings.BoardColor);
        var edge = Paint("║", frame);
        var sideWall = Paint(wall, wallColor, WALL_BG);
        var topWall = edge + Paint(string.Concat(Enumerable.Repeat(wall, BoardColumns)), wallColor, WALL_BG) + edge;

        var inside = side.Covered ? GameOverArt.Cover(game.Width * 2, game.Height) : Cells(side);
        var rows = new List<string> { Paint("╔" + new string('═', BoardColumns) + "╗", frame), topWall };
        rows.AddRange(inside.Select(row => edge + sideWall + row + sideWall + edge));
        rows.Add(topWall);
        rows.Add(Paint("╚" + new string('═', BoardColumns) + "╝", frame));
        return rows.ToArray();
    }

    private string[] Cells(DuelSide side)
    {
        var game = side.Game;
        return Enumerable.Range(0, game.Height).Select(y =>
        {
            var row = new StringBuilder();
            for (var x = 0; x < game.Width; x++)
            {
                var position = new Position(x, y);
                row.Append(position == game.Head
                    ? Paint(side.Alive ? Theme.Head(settings.SnakeColor) : "🔴", WHITE, BOARD_BG)
                    : game[position] switch
                    {
                        CellType.Obstacle => Paint(Theme.OBSTACLE, WHITE, BOARD_BG),
                        // The fruit depends on the cell alone, so the same board looks the same on both sides
                        CellType.Fruit => Paint(Theme.FRUITS[((x * 7) + (y * 13)) % Theme.FRUITS.Length], WHITE, BOARD_BG),
                        CellType.Snake => Paint(Theme.Body(settings.SnakeColor), WHITE, BOARD_BG),
                        _ => Paint("· ", BOARD_DOT, BOARD_BG),
                    });
            }
            return row.ToString();
        }).ToArray();
    }

    private static string Paint(string text, string color, string background = BACKGROUND_GREEN) =>
        text.Pastel(color).PastelBg(background);

    /// <summary>A row of texts centered on columns, which must not overlap.</summary>
    private sealed class Line
    {
        private readonly List<(int Column, string Text, string Color, string Background)> parts = new();

        internal void Center(int column, string text, string color, string background = BACKGROUND_GREEN) =>
            parts.Add((column - (text.Length / 2), text, color, background));

        internal string Render(int width)
        {
            var row = new StringBuilder();
            var at = 0;
            foreach (var (column, text, color, background) in parts.OrderBy(p => p.Column))
            {
                var start = Math.Max(at, column);
                var fit = text[..Math.Clamp(width - start, 0, text.Length)];
                row.Append(Paint(new string(' ', Math.Max(0, start - at)), WHITE)).Append(Paint(fit, color, background));
                at = start + fit.Length;
            }
            return row.Append(Paint(new string(' ', Math.Max(0, width - at)), WHITE)).ToString();
        }
    }
}
