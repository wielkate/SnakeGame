using System.Text;

namespace SnakeGame.Core;

/// <summary>
/// What the model is told. <see cref="Space"/> and <see cref="Food"/> add one number to each move,
/// worked out by the game, and one instruction on how to use it.
/// </summary>
public enum Prompt { Plain, Space, Food }

/// <summary>Asks a local model which way to steer. The model sees the whole board and decides by itself.</summary>
public sealed class AiPlayer(LocalModelClient client, Prompt prompt = Prompt.Plain)
{
    private const string SpaceHint =
        "Each move that does not crash also says how many cells you could still reach after it. " +
        "A move that leaves fewer cells than your length is likely to trap you, so prefer moves with more room.";

    private const string FoodHint =
        "Each move that does not crash also says how many steps the shortest way to food takes if you start with it. " +
        "Prefer the move with the fewest steps and do not go in circles.";

    /// <summary>Any move but straight back, also one that crashes. Null when the answer names none.</summary>
    /// <exception cref="HttpRequestException">The server cannot be reached or answers with an error.</exception>
    public Task<Direction?> AskAsync(Game game, CancellationToken cancellationToken = default)
    {
        var moves = Enum.GetValues<Direction>().Where(d => !Game.AreOpposite(game.Direction, d)).ToList();
        var hint = prompt switch
        {
            Prompt.Space => SpaceHint,
            Prompt.Food => FoodHint,
            _ => "",
        };
        return client.ChooseAsync(Describe(game, prompt), moves, cancellationToken, hint);
    }

    /// <summary>
    /// The board for the model: the head and the food as coordinates, what each move runs into,
    /// and a map with numbered columns and rows. The plain prompt states what is there and gives no advice.
    /// </summary>
    internal static string Describe(Game game, Prompt prompt = Prompt.Plain)
    {
        var head = game.Head;
        var tail = game.Snake.Last();
        var text = new StringBuilder()
            .Append($"Heading: {LocalModelClient.Name(game.Direction)}\n")
            .Append($"Head: {At(head)}\n")
            .Append($"Food: {string.Join(", ", game.Find(CellType.Fruit).OrderBy(f => Math.Abs(f.X - head.X) + Math.Abs(f.Y - head.Y)).Select(At))}\n")
            .Append(prompt == Prompt.Space ? $"Length: {game.Snake.Count}\n" : "")
            .Append("Next cell for each move:\n");
        var body = game.Snake.ToList();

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
            var crashes = what is "wall" or "your body" or "obstacle";
            var more = crashes ? "" : prompt switch
            {
                Prompt.Space => $", {BaselinePlayer.Search(game, body, next, _ => false).Visited} cells reachable",
                Prompt.Food => BaselinePlayer.Search(game, body, next, p => game[p] == CellType.Fruit).Path is { } way
                    ? $", food in {way.Count} steps"
                    : ", no way to food",
                _ => "",
            };
            text.Append($"- {LocalModelClient.Name(move)} to {At(next)}: {what}{more}\n");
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
