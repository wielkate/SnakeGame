using System.Text;

namespace SnakeGame.Core;

/// <summary>The snake that a local model steers. The model sees the whole board and decides by itself.</summary>
public sealed class AiPlayer(LocalModelClient client, TimeSpan timeout)
{
    /// <summary>Moves the model was asked for and did not give in time or in a usable form.</summary>
    public int Fallbacks { get; private set; }

    /// <summary>
    /// The model picks any move but straight back, also one that crashes.
    /// When it gives no answer, the safe move with the most room is made.
    /// </summary>
    public async Task<Direction> NextMoveAsync(Game game, CancellationToken cancellationToken = default)
    {
        var moves = Enum.GetValues<Direction>().Where(d => !Game.AreOpposite(game.Direction, d)).ToList();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            if (await client.ChooseAsync(Describe(game), moves, limit.Token) is { } chosen)
            {
                return chosen;
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
        }

        Fallbacks++;
        return MoveOptions.For(game).MaxBy(o => o.FreeCells)?.Direction ?? game.Direction;
    }

    /// <summary>
    /// The board for the model: the head and the food as coordinates, what each move runs into,
    /// and a map with numbered columns and rows. It states what is there and gives no advice.
    /// </summary>
    internal static string Describe(Game game)
    {
        var head = game.Head;
        var tail = game.Snake.Last();
        var text = new StringBuilder()
            .Append($"Heading: {LocalModelClient.Name(game.Direction)}\n")
            .Append($"Head: {At(head)}\n")
            .Append($"Food: {string.Join(", ", game.Find(CellType.Fruit).OrderBy(f => Math.Abs(f.X - head.X) + Math.Abs(f.Y - head.Y)).Select(At))}\n")
            .Append("Next cell for each move:\n");

        foreach (var move in Enum.GetValues<Direction>().Where(d => !Game.AreOpposite(game.Direction, d)))
        {
            var next = game.Ahead(head, move);
            var what = next.X < 0 || next.Y < 0 || next.X >= game.Width || next.Y >= game.Height ? "wall"
                : next == tail ? "your tail, which moves away"
                : game[next] switch
                {
                    CellType.Snake => "your body",
                    CellType.Fruit => "food",
                    CellType.Obstacle => "obstacle",
                    _ => "empty",
                };
            text.Append($"- {LocalModelClient.Name(move)} to {At(next)}: {what}\n");
        }

        text.Append("Map (columns are x, rows are y):\n   ");
        for (var x = 0; x < game.Width; x++)
        {
            text.Append($"{x,3}");
        }
        for (var y = 0; y < game.Height; y++)
        {
            text.Append($"\n{y,3}");
            for (var x = 0; x < game.Width; x++)
            {
                var position = new Position(x, y);
                var symbol = position == head ? 'H'
                    : position == tail ? 'T'
                    : game[position] switch
                    {
                        CellType.Snake => 'o',
                        CellType.Fruit => 'F',
                        CellType.Obstacle => 'X',
                        _ => '.',
                    };
                text.Append($"{symbol,3}");
            }
        }
        return text.ToString();
    }

    private static string At(Position p) => $"(x={p.X}, y={p.Y})";
}
