using System.Globalization;
using System.Text;

namespace SnakeGame.Core;

/// <summary>One player's numbers for one game.</summary>
public sealed record BenchResult(int Game, int Seed, int Fruits, int Moves, TimeSpan Time, TimeSpan P95Latency, int Invalid, EndReason End)
{
    public static BenchResult Of(int game, int seed, BenchSnake snake) =>
        new(game, seed, snake.Game.Score, snake.Moves, snake.Time, snake.P95Latency, snake.Invalid, snake.End!.Value);
}

/// <summary>The files a benchmark leaves behind, the same numbers in every locale.</summary>
public static class BenchReport
{
    /// <summary>A model name as a folder name: Windows does not allow ':' and '/' would nest folders.</summary>
    public static string Folder(string model) =>
        string.Concat(model.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '_'));

    public static string Name(EndReason reason) => reason switch
    {
        EndReason.ServerError => "server_error",
        _ => reason.ToString().ToLowerInvariant(),
    };

    public static string Csv(string board, string opponent, IEnumerable<BenchResult> results)
    {
        var text = new StringBuilder("game,seed,board,opponent,fruits,moves,time_s,latency_p95_ms,invalid_answers,end_reason\n");
        foreach (var r in results)
        {
            text.Append(CultureInfo.InvariantCulture,
                $"{r.Game},{r.Seed},{board},{opponent},{r.Fruits},{r.Moves},{r.Time.TotalSeconds:0.0},{r.P95Latency.TotalMilliseconds:0},{r.Invalid},{Name(r.End)}\n");
        }
        return text.ToString();
    }

    /// <summary>The averages of one player, and how it did against the other: more fruits wins a game.</summary>
    public static string Summary(string model, string opponent, IReadOnlyList<BenchResult> own, IReadOnlyList<BenchResult> other, string setup,
        IReadOnlyList<BenchResult> baseline)
    {
        var pairs = own.Zip(other).ToList();
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {model} against {opponent}\n\n{setup}\n\n");
        text.Append(CultureInfo.InvariantCulture, $"- Games: {own.Count}\n");
        text.Append(CultureInfo.InvariantCulture,
            $"- Won / drawn / lost: {pairs.Count(p => p.First.Fruits > p.Second.Fruits)} / {pairs.Count(p => p.First.Fruits == p.Second.Fruits)} / {pairs.Count(p => p.First.Fruits < p.Second.Fruits)}\n");
        if (own.Count > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"- Fruits per game: {own.Average(r => r.Fruits):0.0}\n");
            if (baseline.Count > 0)
            {
                text.Append(CultureInfo.InvariantCulture, $"- Baseline fruits per game, same boards: {baseline.Average(r => r.Fruits):0.0}\n");
            }
            text.Append(CultureInfo.InvariantCulture, $"- Moves per game: {own.Average(r => r.Moves):0.0}\n");
            text.Append(CultureInfo.InvariantCulture, $"- Time per game: {own.Average(r => r.Time.TotalSeconds):0.0} s\n");
            if (own.Any(r => r.P95Latency > TimeSpan.Zero)) // a model was asked
            {
                text.Append(CultureInfo.InvariantCulture, $"- p95 latency, average of the games: {own.Average(r => r.P95Latency.TotalMilliseconds):0} ms\n");
                text.Append(CultureInfo.InvariantCulture, $"- Invalid answers: {own.Sum(r => r.Invalid)} of {own.Sum(r => r.Moves)}\n");
            }
            text.Append("\n| End reason | Games |\n|---|---|\n");
            foreach (var group in own.GroupBy(r => r.End).OrderByDescending(g => g.Count()))
            {
                text.Append(CultureInfo.InvariantCulture, $"| {Name(group.Key)} | {group.Count()} |\n");
            }
        }
        return text.ToString();
    }
}
