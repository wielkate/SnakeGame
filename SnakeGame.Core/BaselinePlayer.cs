namespace SnakeGame.Core;

/// <summary>
/// The benchmark's yardstick, with no model and no randomness. It takes the shortest way to a fruit when it can
/// still reach its own tail after eating. Otherwise it follows the tail the long way round and waits.
/// </summary>
public static class BaselinePlayer
{
    public static Direction Choose(Game game)
    {
        var body = game.Snake.ToList(); // head first
        var moves = Enum.GetValues<Direction>()
            .Where(d => !Game.AreOpposite(game.Direction, d))
            .Select(d => (Direction: d, Cell: game.Ahead(body[0], d)))
            .Where(m => IsOpen(game, m.Cell) && (!body.Contains(m.Cell) || m.Cell == body[^1]))
            .ToList();
        if (moves.Count == 0)
        {
            return game.Direction; // nothing saves it
        }

        var toFruit = moves
            .Select(m => (m.Direction, Path: Search(game, body, m.Cell, p => game[p] == CellType.Fruit).Path))
            .Where(m => m.Path != null && ReachesTail(game, Follow(game, body, m.Path)))
            .OrderBy(m => m.Path!.Count)
            .ToList();
        if (toFruit.Count > 0)
        {
            return toFruit[0].Direction;
        }

        return moves
            .Select(m =>
            {
                var after = Follow(game, body, new[] { m.Cell });
                var tail = Search(game, after, after[0], p => p == after[^1]);
                return (m.Direction, Safe: tail.Path != null, Room: tail.Path?.Count ?? tail.Visited);
            })
            .OrderByDescending(m => m.Safe)
            .ThenByDescending(m => m.Room)
            .First().Direction;
    }

    internal static bool IsOpen(Game game, Position p) =>
        p.X >= 0 && p.Y >= 0 && p.X < game.Width && p.Y < game.Height && game[p] != CellType.Obstacle;

    /// <summary>The snake after it has moved along the path: it grows on a fruit.</summary>
    private static List<Position> Follow(Game game, List<Position> body, IEnumerable<Position> path)
    {
        var after = new List<Position>(body);
        foreach (var cell in path)
        {
            after.Insert(0, cell);
            if (game[cell] != CellType.Fruit)
            {
                after.RemoveAt(after.Count - 1);
            }
        }
        return after;
    }

    private static bool ReachesTail(Game game, List<Position> body) =>
        Search(game, body, body[0], p => p == body[^1]).Path != null;

    /// <summary>
    /// Breadth first from the start. Gives the shortest path to the goal, start included, or null when there
    /// is none, and the number of cells that can be reached. The body is in the way, except for the tail.
    /// </summary>
    internal static (List<Position>? Path, int Visited) Search(Game game, List<Position> body, Position start, Func<Position, bool> goal)
    {
        var blocked = body.Take(body.Count - 1).ToHashSet();
        blocked.Remove(start); // the head itself, when the search starts there
        var from = new Dictionary<Position, Position> { [start] = start };
        var queue = new Queue<Position>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var cell))
        {
            if (goal(cell))
            {
                var path = new List<Position> { cell };
                while (cell != start)
                {
                    cell = from[cell];
                    path.Add(cell);
                }
                path.Reverse();
                return (path, from.Count);
            }

            foreach (var direction in Enum.GetValues<Direction>())
            {
                var next = game.Ahead(cell, direction);
                if (IsOpen(game, next) && !blocked.Contains(next) && from.TryAdd(next, cell))
                {
                    queue.Enqueue(next);
                }
            }
        }
        return (null, from.Count);
    }
}
