namespace SnakeGame.Core;

/// <summary>A move that does not crash, and how many cells can still be reached after it.</summary>
public sealed record MoveOption(Direction Direction, int FreeCells);

/// <summary>Works out what a player of the game needs to know for the next move.</summary>
public static class MoveOptions
{
    public static IReadOnlyList<MoveOption> For(Game game) =>
        Enum.GetValues<Direction>()
            .Where(d => !Game.AreOpposite(game.Direction, d) && game.IsOpen(game.Ahead(game.Head, d)))
            .Select(d => new MoveOption(d, Reachable(game, game.Ahead(game.Head, d))))
            .ToList();

    // Flood fill
    private static int Reachable(Game game, Position start)
    {
        var seen = new HashSet<Position> { start };
        var waiting = new Queue<Position>();
        waiting.Enqueue(start);
        while (waiting.TryDequeue(out var from))
        {
            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = game.Ahead(from, direction);
                if (game.IsOpen(next) && seen.Add(next))
                {
                    waiting.Enqueue(next);
                }
            }
        }
        return seen.Count;
    }
}
