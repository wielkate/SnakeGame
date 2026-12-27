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
/// Two boards side by side and a big score over each, on a <see cref="Glow"/> that fills the window.
/// In a window too low for the big scores, they are written on one line.
/// </summary>
internal sealed class DuelScreen(GameSettings settings)
{
    private const int Gap = 10;
    private const int ScoreRows = 8;
    private const int ExtraRows = 3; // 1 above boards, 1 below boards, 1 above keys

    // Light green at the top of a big score, darker towards the bottom
    private static readonly string[] ScoreGradient = { SHIMMER_BRIGHT, RAIN_HEAD, "9ddfaa", SHIMMER_SOFT, "7fbf8a", "6fae7c", GREEN };

    private string[] drawn = Array.Empty<string>();
    private Glow? glow;
    private int left;
    private int top;
    private bool big = true;

    private int BoardColumns => settings.BoardWidth * 2;
    private int FrameColumns => BoardColumns + 2;
    private int Columns => (FrameColumns * 2) + Gap;

    /// <summary>The smallest window the screen fits in.</summary>
    internal static (int Columns, int Rows) RequiredSize(GameSettings settings) =>
        ((settings.BoardWidth * 4) + 4 + Gap, settings.BoardHeight + 6 + ExtraRows);

    /// <summary>Writes the rows that changed since the last call. The first call paints the whole window.</summary>
    internal void Draw(DuelSide first, DuelSide second, DuelInfo info)
    {
        if (glow == null)
        {
            var (width, height) = (Console.WindowWidth, Console.WindowHeight);
            big = height >= settings.BoardHeight + 6 + ScoreRows + 1 + ExtraRows;
            var rows = Frame(first, second, info).Length;
            left = Math.Max(0, (width - Columns) / 2);
            top = Math.Max(0, (height - rows) / 2);
            glow = new Glow(width, height);
            var background = new StringBuilder();
            for (var row = 0; row < height; row++)
            {
                // Not the very last cell: writing there can scroll the console
                background.Append($"\u001b[{row + 1};1H").Append(glow.Space(row, 0, row == height - 1 ? width - 1 : width));
            }
            Console.Write(background);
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
    }

    internal string[] Frame(DuelSide first, DuelSide second, DuelInfo info)
    {
        var sides = new[] { first, second };
        var header = big ? BigHeader(sides, info) : SmallHeader(sides, info);
        // Before the first draw there is no window to fill, only the screen itself
        var light = glow ?? new Glow(Columns, header.Length + settings.BoardHeight + 4 + ExtraRows);

        var rows = new List<string>(header.Select((line, i) => line.Render(light, left, top + i, Columns)));
        rows.Add(new Line().Render(light, left, top + rows.Count, Columns));

        var boardTop = top + rows.Count;
        var (mine, theirs) = (Board(light, first, left, boardTop), Board(light, second, left + FrameColumns + Gap, boardTop));
        rows.AddRange(mine.Select((row, i) => row + light.Space(boardTop + i, left + FrameColumns, left + FrameColumns + Gap) + theirs[i]));

        rows.Add(new Line().Render(light, left, top + rows.Count, Columns));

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
        rows.Add(under.Render(light, left, top + rows.Count, Columns));

        rows.Add(new Line().Render(light, left, top + rows.Count, Columns));

        var keys = new Line();
        keys.Center(Columns / 2, info.Keys, MUTED);
        rows.Add(keys.Render(light, left, top + rows.Count, Columns));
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
        var lines = Enumerable.Range(0, ScoreRows + 4).Select(_ => new Line()).ToArray();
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

        // The title on top, the rest spread over every other row without colliding with status
        for (var i = 0; i < info.Center.Length && i * 2 < lines.Length - 1; i++)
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
    /// <param name="column">Where on the window the board starts, for the background of its frame.</param>
    private string[] Board(Glow light, DuelSide side, int column, int row)
    {
        var game = side.Game;
        var frame = side.Alive ? GREEN : RED;
        var wallColor = side.Alive ? Theme.WallColor(settings.BoardColor) : RED;
        var wall = Theme.Board(settings.BoardColor);
        string Edge(int at, int down) => light.Text(column + at, row + down, "║", frame);
        var sideWall = Paint(wall, wallColor, WALL_BG);
        var topWall = Paint(string.Concat(Enumerable.Repeat(wall, BoardColumns)), wallColor, WALL_BG);

        var inside = (side.Covered ? GameOverArt.Cover(game.Width * 2, game.Height) : Cells(side))
            .Select(cells => sideWall + cells + sideWall)
            .Prepend(topWall)
            .Append(topWall)
            .ToArray();

        var rows = new List<string> { light.Text(column, row, "╔" + new string('═', BoardColumns) + "╗", frame) };
        rows.AddRange(inside.Select((cells, i) => Edge(0, i + 1) + cells + Edge(FrameColumns - 1, i + 1)));
        rows.Add(light.Text(column, row + rows.Count, "╚" + new string('═', BoardColumns) + "╝", frame));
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

        /// <param name="left">The window's column and row the line starts on.</param>
        internal string Render(Glow light, int left, int top, int width)
        {
            var row = new StringBuilder();
            var at = 0;
            foreach (var (column, text, color, background) in parts.OrderBy(p => p.Column))
            {
                var start = Math.Max(at, column);
                var fit = text[..Math.Clamp(width - start, 0, text.Length)];
                row.Append(light.Space(top, left + at, left + start));
                // Without a background of its own a text lies on the light
                row.Append(background == BACKGROUND_GREEN ? light.Text(left + start, top, fit, color) : Paint(fit, color, background));
                at = start + fit.Length;
            }
            return row.Append(light.Space(top, left + at, left + width)).ToString();
        }
    }
}