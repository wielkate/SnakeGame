using System.Diagnostics;
using System.Net;
using SnakeGame.Core;

namespace SnakeGame.Evals;

/// <summary>One request and what came back. Latency covers the whole call, not just the model's thinking.</summary>
internal sealed record Observation(
    string Model,
    string CaseId,
    int Run,
    double LatencyMs,
    int PromptTokens,
    int OutputTokens,
    int ThoughtTokens,
    GameSettings? Settings,
    string[] Failures,
    string? Error)
{
    public bool Passed => Error is null && Failures.Length == 0;
}

/// <summary>Everything one model was asked in a run, and why it stopped if it stopped early. Without a price there is no cost.</summary>
internal sealed record ModelRun(
    string Model,
    IReadOnlyList<Observation> Observations,
    int PlannedRequests,
    string? StoppedBecause,
    TokenPrice? Price = null);

internal static class Runner
{
    /// <summary>
    /// Asks every case <paramref name="runs"/> times in a row before moving on to the next case.
    /// The client must have retries off, so that each call is exactly one request against the quota.
    /// </summary>
    public static async Task<ModelRun> RunAsync(
        string model,
        OpenRouterClient client,
        IReadOnlyList<EvalCase> cases,
        int runs,
        TextWriter log,
        CancellationToken cancellationToken)
    {
        var observations = new List<Observation>();
        var total = cases.Count * runs;
        string? stopped = null;

        for (var i = 0; i < total && stopped is null; i++)
        {
            var run = i % runs + 1;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (observation, stop) = await AskAsync(model, client, cases[i / runs], run, cancellationToken);

                observations.Add(observation);
                log.WriteLine(Line(model, observations.Count, total, run, observation));
                stopped = stop;
            }
            catch (OperationCanceledException)
            {
                stopped = "interrupted";
            }
        }

        return new ModelRun(model, observations, total, stopped);
    }

    private static async Task<(Observation Observation, string? Stop)> AskAsync(
        string model, OpenRouterClient client, EvalCase c, int run, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            var result = await client.GenerateAsync(c.Prompt, cancellationToken);
            var failures = Checks.Failures(c, result.Settings).ToArray();

            return (new Observation(model, c.Id, run, Elapsed(started), result.PromptTokens, result.OutputTokens,
                result.ThoughtTokens, result.Settings, failures, null), null);
        }
        catch (HttpRequestException e)
        {
            // A used-up quota or credit balance, a rejected key or an unknown model fail every case alike, so asking more would only waste quota
            var stop = e.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.PaymentRequired or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound
                ? $"HTTP {(int)e.StatusCode}: the quota or credits are used up, the key was rejected or the model does not exist"
                : null;

            return (Failed(model, c, run, started, e.StatusCode is null ? $"network: {e.Message}" : e.Message), stop);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (Failed(model, c, run, started, "timed out"), null);
        }
        catch (InvalidOperationException e)
        {
            // The model answered without usable text, for example when it blocked the prompt
            return (Failed(model, c, run, started, e.Message), null);
        }
    }

    private static Observation Failed(string model, EvalCase c, int run, long started, string error) =>
        new(model, c.Id, run, Elapsed(started), 0, 0, 0, null, [], error);

    private static double Elapsed(long started) => Stopwatch.GetElapsedTime(started).TotalMilliseconds;

    private static string Line(string model, int done, int total, int run, Observation o)
    {
        var status = o.Error is not null ? $"ERROR {o.Error}" : o.Passed ? "PASS" : $"FAIL {string.Join("; ", o.Failures)}";
        var cost = o.Error is null ? $"{o.LatencyMs:F0} ms, {o.PromptTokens}+{o.OutputTokens}+{o.ThoughtTokens} tokens" : $"{o.LatencyMs:F0} ms";
        return $"[{model}] {done}/{total} run {run} {o.CaseId}: {status} ({cost})";
    }
}
