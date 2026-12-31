using System.Text;

namespace SnakeGame.Core;

/// <summary>
/// What differs from the plain prompt. <see cref="Reason"/> has the model write a sentence before its move.
/// <see cref="History"/> tells it its last moves and how long it has not eaten. Neither works anything out for it.
/// </summary>
public enum Prompt { Plain, Reason, History }

/// <summary>
/// Asks a local model which way to steer. The model sees the whole board and decides by itself.
/// One player plays one game: <see cref="Prompt.History"/> remembers the moves made so far.
/// </summary>
public sealed class AiPlayer(LocalModelClient client, Prompt prompt = Prompt.Plain)
{
    private const int RememberedMoves = 12;

    private const string ReasonHint =
        "Before the move, give a reason in one short sentence: where the food is from your head, " +
        "which moves would end the game, and so which move you take.";

    private const string HistoryHint =
        "You also see your last moves and how many moves ago you ate. The game ends after too many moves without food. " +
        "If your moves repeat, you are going in circles: take a different way.";

    private readonly Queue<Direction> past = new();
    private int score;
    private int hungry;
    private bool moved;

    /// <summary>Any move but straight back, also one that crashes. Null when the answer names none.</summary>
    /// <exception cref="HttpRequestException">The server cannot be reached or answers with an error.</exception>
    public Task<Direction?> AskAsync(Game game, CancellationToken cancellationToken = default)
    {
        var moves = Enum.GetValues<Direction>().Where(d => !Game.AreOpposite(game.Direction, d)).ToList();
        var hint = prompt switch
        {
            Prompt.Reason => ReasonHint,
            Prompt.History => HistoryHint,
            _ => "",
        };
        var state = Describe(game);
        if (prompt == Prompt.History)
        {
            Remember(game);
            state = $"Your last moves, oldest first: {(past.Count == 0 ? "none" : string.Join(", ", past.Select(LocalModelClient.Name)))}\n" +
                $"Moves since you last ate: {hungry} (the game ends at {game.Width * game.Height})\n{state}";
        }
        return client.ChooseAsync(state, moves, cancellationToken, hint, prompt == Prompt.Reason);
    }

    // Asked once per move, so the current direction is the move made since the last question,
    // also when the answer was unusable and the snake went straight on
    private void Remember(Game game)
    {
        if (moved)
        {
            past.Enqueue(game.Direction);
            if (past.Count > RememberedMoves)
            {
                past.Dequeue();
            }
            hungry = game.Score > score ? 0 : hungry + 1;
        }
        score = game.Score;
        moved = true;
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
