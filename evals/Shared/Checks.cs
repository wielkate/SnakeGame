using SnakeGame.Core;

namespace SnakeGame.Evals;

/// <summary>Compares the settings that came back with what a case in cases.json expects.</summary>
internal static class Checks
{
    private static readonly Dictionary<string, Func<GameSettings, object>> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["snakeColor"] = s => s.SnakeColor,
        ["boardColor"] = s => s.BoardColor,
        ["boardHeight"] = s => s.BoardHeight,
        ["boardWidth"] = s => s.BoardWidth,
        ["fruitsNumber"] = s => s.FruitsNumber,
        ["obstaclesNumber"] = s => s.ObstaclesNumber,
        ["speed"] = s => s.Speed,
    };

    private static readonly GameSettings Defaults = new();

    /// <summary>What is wrong with the settings, one text per problem. Empty when the case passes.</summary>
    /// <exception cref="ArgumentException">The case names a setting that does not exist, or a range for a setting that is not a number.</exception>
    public static IReadOnlyList<string> Failures(EvalCase c, GameSettings settings)
    {
        var failures = c.Expect
            .Where(e => !Meets(Get(e.Key, settings), e.Value.ToString()))
            .Select(e => $"{e.Key} is {Get(e.Key, settings)}, wanted {e.Value}")
            .ToList();

        if (c.RestDefault)
        {
            failures.AddRange(Fields.Keys
                .Where(f => !c.Expect.ContainsKey(f) && !Get(f, settings).Equals(Get(f, Defaults)))
                .Select(f => $"{f} is {Get(f, settings)}, default {Get(f, Defaults)}"));
        }

        return failures;
    }

    private static object Get(string field, GameSettings settings) =>
        Fields.TryGetValue(field, out var get)
            ? get(settings)
            : throw new ArgumentException($"'{field}' is not a setting. Settings: {string.Join(", ", Fields.Keys)}.");

    /// <summary>"Fast", "Slow|Medium" (either), or "&gt;=18 &lt;=24" (every term must hold).</summary>
    private static bool Meets(object actual, string wanted) =>
        wanted.Split('|').Any(option => option.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(term => Term(actual, term)));

    private static bool Term(object actual, string term)
    {
        if (!term.StartsWith(">=") && !term.StartsWith("<="))
        {
            return string.Equals(actual.ToString(), term, StringComparison.OrdinalIgnoreCase);
        }

        if (actual is not int number)
        {
            throw new ArgumentException($"'{term}' is a range, but {actual} is not a number.");
        }

        var limit = int.Parse(term[2..]);
        return term[0] == '>' ? number >= limit : number <= limit;
    }
}
