namespace SnakeGame.Evals;

/// <summary>US dollars per million tokens. Thinking tokens are billed as output.</summary>
internal sealed record TokenPrice(double InputPerMillion, double OutputPerMillion)
{
    public double Cost(int promptTokens, int outputTokens, int thoughtTokens) =>
        (promptTokens * InputPerMillion + (outputTokens + thoughtTokens) * OutputPerMillion) / 1_000_000;
}

/// <summary>How one case did over all the runs it got.</summary>
/// <param name="Consistency">The share of answers equal to the most common one. Null with fewer than two answers.</param>
internal sealed record CaseStats(
    EvalCase Case,
    int Runs,
    int Passed,
    int Errors,
    double? Consistency,
    double? P50Ms,
    string[] Problems)
{
    /// <summary>Passed some runs and failed others: the case a single run could have gone either way on.</summary>
    public bool Flaky => Passed > 0 && Passed < Runs;
}

internal sealed record ModelStats(
    string Model,
    IReadOnlyList<CaseStats> Cases,
    int Requests,
    int PlannedRequests,
    int Passed,
    int Errors,
    int AlwaysPassing,
    int Flaky,
    double? Consistency,
    double? P50Ms,
    double? P95Ms,
    double MeanPromptTokens,
    double MeanOutputTokens,
    double MeanThoughtTokens,
    double? Cost,
    double? CostPerRequest,
    string? StoppedBecause)
{
    /// <summary>Errors count as failures: a player who gets an error does not get the game they asked for.</summary>
    public double PassRate => Requests == 0 ? 0 : (double)Passed / Requests;
}

internal static class Stats
{
    /// <summary>Nearest-rank percentile. Null when there are no values.</summary>
    public static double? Percentile(IReadOnlyCollection<double> values, double percent)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var sorted = values.Order().ToList();
        var rank = (int)Math.Ceiling(percent / 100.0 * sorted.Count);
        return sorted[Math.Clamp(rank, 1, sorted.Count) - 1];
    }

    public static CaseStats ForCase(EvalCase c, IReadOnlyCollection<Observation> observations)
    {
        var answered = observations.Where(o => o.Settings is not null).ToList();
        var groups = answered.GroupBy(o => o.Settings).ToList();

        // Failed checks and errors, most common first, so the likeliest cause is read first
        var problems = observations
            .SelectMany(o => o.Error is not null ? new[] { $"error: {o.Error}" } : o.Failures)
            .GroupBy(text => text)
            .OrderByDescending(g => g.Count())
            .Take(3)
            .Select(g => observations.Count > 1 ? $"{g.Key} (x{g.Count()})" : g.Key)
            .ToArray();

        return new CaseStats(
            c,
            observations.Count,
            observations.Count(o => o.Passed),
            observations.Count(o => o.Error is not null),
            answered.Count < 2 ? null : (double)groups.Max(g => g.Count()) / answered.Count,
            Percentile(answered.Select(o => o.LatencyMs).ToList(), 50),
            problems);
    }

    /// <summary>Cases that were never asked (a run cut short) are left out rather than counted as failures.</summary>
    public static ModelStats ForModel(ModelRun run, IReadOnlyList<EvalCase> cases)
    {
        var byCase = run.Observations.ToLookup(o => o.CaseId);
        var perCase = cases
            .Where(c => byCase.Contains(c.Id))
            .Select(c => ForCase(c, byCase[c.Id].ToList()))
            .ToList();

        var answered = run.Observations.Where(o => o.Settings is not null).ToList();
        var latencies = answered.Select(o => o.LatencyMs).ToList();
        var cost = run.Price is { } price ? answered.Sum(o => price.Cost(o.PromptTokens, o.OutputTokens, o.ThoughtTokens)) : (double?)null;
        var consistencies = perCase.Where(c => c.Consistency is not null).Select(c => c.Consistency!.Value).ToList();

        return new ModelStats(
            run.Model,
            perCase,
            run.Observations.Count,
            run.PlannedRequests,
            run.Observations.Count(o => o.Passed),
            run.Observations.Count(o => o.Error is not null),
            perCase.Count(c => c.Passed == c.Runs),
            perCase.Count(c => c.Flaky),
            consistencies.Count == 0 ? null : consistencies.Average(),
            Percentile(latencies, 50),
            Percentile(latencies, 95),
            answered.Count == 0 ? 0 : answered.Average(o => o.PromptTokens),
            answered.Count == 0 ? 0 : answered.Average(o => o.OutputTokens),
            answered.Count == 0 ? 0 : answered.Average(o => o.ThoughtTokens),
            cost,
            answered.Count == 0 ? null : cost / answered.Count,
            run.StoppedBecause);
    }
}
