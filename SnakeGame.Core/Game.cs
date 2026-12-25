namespace SnakeGame.Core;

/// <summary>The rules of the game: no console, sound or timing.</summary>
public class Game
{
    private readonly CellType[,] cells;
    private readonly LinkedList<Position> snake = new(); // head is first
    private readonly Random random;

    public Game(int width, int height, int fruits, int obstacles, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 3);

        Width = width;
        Height = height;
        this.random = random;
        cells = new CellType[width, height];

        Occupy(new Position(0, 0));
        Occupy(new Position(0, 1));
        PlaceObstacles(obstacles);
        for (var i = 0; i < fruits; i++)
        {
            PlaceFruit();
        }
    }

    public int Width { get; }
    public int Height { get; }
    public int Score { get; private set; }
    public bool IsOver { get; private set; }
    public Direction Direction { get; private set; } = Direction.Down;
    public Position Head => snake.First!.Value;
    public IReadOnlyCollection<Position> Snake => snake;
    public CellType this[Position position] => cells[position.X, position.Y];

    /// <summary>Moves the snake one cell. A turn straight back is ignored.</summary>
    public TickResult Tick(Direction requested)
    {
        if (IsOver)
        {
            throw new InvalidOperationException("The game is over.");
        }

        if (!AreOpposite(Direction, requested))
        {
            Direction = requested;
        }

        var next = Next(Head, Direction);
        if (!IsInside(next))
        {
            return End(TickResult.HitWall);
        }

        var target = this[next];
        if (target == CellType.Obstacle)
        {
            return End(TickResult.HitObstacle);
        }

        // The tail moves away on this tick, unless the snake is eating
        if (target == CellType.Snake && next != snake.Last!.Value)
        {
            return End(TickResult.HitSelf);
        }

        var eating = target == CellType.Fruit;
        if (!eating)
        {
            cells[snake.Last!.Value.X, snake.Last.Value.Y] = CellType.Free;
            snake.RemoveLast();
        }

        Occupy(next);

        if (!eating)
        {
            return TickResult.Moved;
        }

        Score++;
        PlaceFruit();
        return Find(CellType.Fruit).Any() ? TickResult.AteFruit : End(TickResult.Won);
    }

    /// <summary>Positions of every cell of the given type.</summary>
    public IEnumerable<Position> Find(CellType type)
    {
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (cells[x, y] == type)
                {
                    yield return new Position(x, y);
                }
            }
        }
    }

    private TickResult End(TickResult result)
    {
        IsOver = true;
        return result;
    }

    private void Occupy(Position position)
    {
        cells[position.X, position.Y] = CellType.Snake;
        snake.AddFirst(position);
    }

    private void PlaceFruit()
    {
        var free = Find(CellType.Free).ToList();
        if (free.Count == 0)
        {
            return;
        }

        var position = free[random.Next(free.Count)];
        cells[position.X, position.Y] = CellType.Fruit;
    }

    /// <summary>Where a move in this direction would take the head.</summary>
    internal Position Ahead(Position from, Direction direction) => Next(from, direction);

    /// <summary>True when the snake can be on this cell after the next move: inside, and no obstacle or body.</summary>
    internal bool IsOpen(Position p) =>
        IsInside(p) && (this[p] is CellType.Free or CellType.Fruit || p == snake.Last!.Value);

    // Obstacles never touch each other or the walls, so every free cell stays reachable
    private void PlaceObstacles(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var candidates = Find(CellType.Free).Where(CanHoldObstacle).ToList();
            if (candidates.Count == 0)
            {
                return;
            }

            var position = candidates[random.Next(candidates.Count)];
            cells[position.X, position.Y] = CellType.Obstacle;
        }
    }

    private bool CanHoldObstacle(Position position)
    {
        var touchesWall = position.X == 0 || position.Y == 0 || position.X == Width - 1 || position.Y == Height - 1;
        var nearStart = position.X <= 3 && position.Y <= 5;
        return !touchesWall && !nearStart && !Find(CellType.Obstacle).Any(other =>
            Math.Abs(other.X - position.X) <= 1 && Math.Abs(other.Y - position.Y) <= 1);
    }

    private bool IsInside(Position p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

    private static Position Next(Position p, Direction direction) => direction switch
    {
        Direction.Up => p with { Y = p.Y - 1 },
        Direction.Down => p with { Y = p.Y + 1 },
        Direction.Left => p with { X = p.X - 1 },
        _ => p with { X = p.X + 1 },
    };

    internal static bool AreOpposite(Direction a, Direction b) => (a, b) is
        (Direction.Up, Direction.Down) or (Direction.Down, Direction.Up) or
        (Direction.Left, Direction.Right) or (Direction.Right, Direction.Left);
}
