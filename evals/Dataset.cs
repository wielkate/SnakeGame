using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Evals;

/// <param name="Expect">Setting name to what it must be (a number or text), see <see cref="Checks"/>.</param>
/// <param name="RestDefault">Every setting not in <paramref name="Expect"/> must stay at its default.</param>
internal sealed record EvalCase(string Id, string Category, string Prompt, Dictionary<string, JsonElement> Expect, bool RestDefault = false);

internal static class EvalDataset
{
    private sealed record FileShape(EvalCase[]? Cases);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static IReadOnlyList<EvalCase> Load(string path) => Parse(File.ReadAllText(path), path);

    /// <summary>Throws <see cref="InvalidDataException"/> for a file that cannot be used, naming the case at fault.</summary>
    public static IReadOnlyList<EvalCase> Parse(string json, string source = "cases")
    {
        EvalCase[] cases;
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

            try
            {
                // Checking against any settings finds a misspelled setting or an unreadable range now, not in the middle of a run
                Checks.Failures(c, new GameSettings());
            }
            catch (Exception e) when (e is ArgumentException or FormatException)
            {
                throw new InvalidDataException($"{source}: case '{c.Id}': {e.Message}", e);
            }
        }

        return cases;
    }
}
