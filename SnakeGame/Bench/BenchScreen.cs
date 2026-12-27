using SnakeGame.Core;
using static SnakeGame.Colors;

namespace SnakeGame;

/// <summary>The benchmark on the <see cref="DuelScreen"/>: a model on each side, its numbers under its board.</summary>
internal sealed class BenchScreen(GameSettings settings, string[] models)
{
    private readonly DuelScreen screen = new(settings);
    private int? baseline;

    /// <summary>What the baseline scored on the board of the game now shown.</summary>
    internal void ShowBaseline(int fruits) => baseline = fruits;

    /// <summary>The columns and rows the screen needs for these settings.</summary>
    internal static (int Columns, int Rows) RequiredSize(GameSettings settings) => DuelScreen.RequiredSize(settings);

    internal void Draw(int game, int games, TimeSpan time, BenchSnake[] snakes, (int Left, int Right) wins) =>
        screen.Draw(Side(0, snakes[0], wins.Left), Side(1, snakes[1], wins.Right), Info(game, games, time));

    internal string[] Frame(int game, int games, TimeSpan time, BenchSnake[] snakes, (int Left, int Right) wins) =>
        screen.Frame(Side(0, snakes[0], wins.Left), Side(1, snakes[1], wins.Right), Info(game, games, time));

    internal static string Clock(TimeSpan time) => $"{(int)time.TotalMinutes:00}:{time.Seconds:00}.{time.Milliseconds / 100}";

    private DuelSide Side(int side, BenchSnake snake, int wins)
    {
        var alive = snake.End is null or EndReason.Won;
        var status = snake.End switch { null => "● ALIVE", EndReason.Won => "★ WON", _ => "✖ FAILED" };
        return new DuelSide(models[side], snake.Game, status, alive, Covered: !alive, Flash: 0,
            $"p95 ms {snake.P95Latency.TotalMilliseconds:0}", $"invalid {snake.Invalid}", $"wins {wins}");
    }

    private DuelInfo Info(int game, int games, TimeSpan time)
    {
        var center = new List<(string, string)> { ($"GAME {game} / {games}", RAIN_HEAD), (Clock(time), WHITE), ("vs", MUTED) };
        if (baseline is { } target)
        {
            center.Add(("baseline", BROWN));
            center.Add((target.ToString(), YELLOW));
        }
        return new DuelInfo(center.ToArray(), Array.Empty<string>(), "Q quits");
    }
}
