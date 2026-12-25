using System.Diagnostics;
using System.Text;

namespace SnakeGame.Core;

/// <summary>The snake that a local model steers. The model sees the whole board and decides by itself.</summary>
public sealed class AiPlayer(LocalModelClient client, TimeSpan timeout)
{
    private (Game Game, Task<Direction?> Answer, CancellationTokenSource Cancel)? pending;

    /// <summary>Moves the model was asked for and did not give in time or in a usable form.</summary>
    public int Fallbacks { get; private set; }

    /// <summary>How long the model took over its last request, null before the first one ends.</summary>
    public TimeSpan? LastAnswerTime { get; private set; }

    /// <summary>
    /// For a game that waits. The model picks any move but straight back, also one that crashes.
    /// When it gives no answer, the safe move with the most room is made.
    /// </summary>
    public async Task<Direction> NextMoveAsync(Game game, CancellationToken cancellationToken = default) =>
        await AskAsync(game, cancellationToken)
        ?? MoveOptions.For(game).MaxBy(o => o.FreeCells)?.Direction
        ?? game.Direction;

    /// <summary>
    /// For a game that does not wait: sends the board to the model, unless a request still runs.
    /// Call it right after a move, so the model has the whole pause between moves to answer.
    /// </summary>
    public void Ask(Game game)
    {
        if (pending is { } old && old.Game != game)
        {
            Stop();
        }

        if (pending == null)
        {
            var cancel = new CancellationTokenSource();
            pending = (game, AskAsync(game, cancel.Token), cancel);
        }
    }

    /// <summary>
    /// The direction for the next move, without blocking. With no answer yet the snake goes straight on,
    /// as it does when a player presses nothing. An answer is applied when it arrives, however far the
    /// snake has moved since it was asked for.
    /// </summary>
    public Direction Steer(Game game)
    {
        if (pending is not { } request || request.Game != game || !request.Answer.IsCompleted)
        {
            return game.Direction;
        }

        pending = null;
        request.Cancel.Dispose();
        return request.Answer.GetAwaiter().GetResult() ?? game.Direction;
    }

    /// <summary>Waits until the request that <see cref="Ask"/> started is answered, without applying it.</summary>
    public Task WaitForAnswerAsync() => pending?.Answer ?? Task.CompletedTask;

    /// <summary>Drops the request that still runs, so the server is free for the next game.</summary>
    public void Stop()
    {
        pending?.Cancel.Cancel();
        pending = null;
    }

    // The game is only read before the first await: it may move on while the model thinks
    private async Task<Direction?> AskAsync(Game game, CancellationToken cancellationToken)
    {
        var moves = Enum.GetValues<Direction>().Where(d => !Game.AreOpposite(game.Direction, d)).ToList();
        var state = Describe(game);
        var started = Stopwatch.GetTimestamp();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            if (await client.ChooseAsync(state, moves, limit.Token) is { } chosen)
            {
                LastAnswerTime = Stopwatch.GetElapsedTime(started);
                return chosen;
            }
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
        }

        LastAnswerTime = Stopwatch.GetElapsedTime(started);
        Fallbacks++;
        return null;
    }

    /// <summary>
    /// The board for the model: the head and the food as coordinates, what each move runs into,
    /// and a map with one character a cell, so the request stays short and quick to read. It states what is there and gives no advice.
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

        // One character a cell: the model reads the whole request again for every move
        text.Append("Map (one character a cell; the top line is x modulo 10, each row starts with its y):\n   ");
        for (var x = 0; x < game.Width; x++)
        {
            text.Append(x % 10);
        }
        for (var y = 0; y < game.Height; y++)
        {
            text.Append($"\n{y,2} ");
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
                text.Append(symbol);
            }
        }
        return text.ToString();
    }

    private static string At(Position p) => $"(x={p.X}, y={p.Y})";
}
