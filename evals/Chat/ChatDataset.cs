using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Evals;

/// <summary>
/// A scripted setup chat: the player says each of <paramref name="Turns"/> in order, and the model answers each one.
/// </summary>
/// <param name="Expect">What the settings must satisfy at the end of the chat, see <see cref="Checks"/>. Open topics count as their defaults.</param>
/// <param name="Settled">How many of the six topics the chat must have settled by the end. Catches a model that fills in what the player never said.</param>
internal sealed record ChatCase(string Id, string Category, string[] Turns, Dictionary<string, JsonElement> Expect, int? Settled = null)
{
    /// <summary>The same case as a one-shot one, so that the stats and the report can handle it. The prompt is the whole script.</summary>
    public EvalCase ToEvalCase() => new(Id, Category, string.Join(" / ", Turns), Expect);
}

internal static class ChatDataset
{
    private sealed record FileShape(ChatCase[]? Cases);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<ChatCase> Load(string path) => Parse(File.ReadAllText(path), path);

    /// <summary>Throws <see cref="InvalidDataException"/> for a file that cannot be used, naming the case at fault.</summary>
    public static IReadOnlyList<ChatCase> Parse(string json, string source = "chat-cases")
    {
        ChatCase[] cases;
        try
        {
            cases = JsonSerializer.Deserialize<FileShape>(json, Options)?.Cases ?? [];
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{source} is not valid: {e.Message}", e);
        }

        if (cases.Length == 0)
        {
            throw new InvalidDataException($"{source} has no cases.");
        }

        var ids = new HashSet<string>();
        foreach (var c in cases)
        {
            if (!ids.Add(c.Id))
            {
                throw new InvalidDataException($"{source}: the id '{c.Id}' is used more than once.");
            }

            if (c.Turns is not { Length: > 0 } || c.Turns.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidDataException($"{source}: case '{c.Id}' needs at least one turn, and no turn may be empty.");
            }

            if (c.Settled is < 0 or > SettingsDraft.TopicCount)
            {
                throw new InvalidDataException($"{source}: case '{c.Id}': settled must be from 0 to {SettingsDraft.TopicCount}.");
            }

            try
            {
                // Checking against any settings finds a misspelled setting or an unreadable range now, not in the middle of a run
                Checks.Failures(c.ToEvalCase(), new GameSettings());
            }
            catch (Exception e) when (e is ArgumentException or FormatException)
            {
                throw new InvalidDataException($"{source}: case '{c.Id}': {e.Message}", e);
            }
        }

        return cases;
    }
}
