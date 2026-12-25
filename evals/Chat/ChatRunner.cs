using System.Diagnostics;
using System.Text.RegularExpressions;
using SnakeGame.Core;

namespace SnakeGame.Evals;

/// <summary>
/// Plays scripted setup chats the way the game does: the whole chat so far goes to the model on every turn, its answers are
/// kept as it wrote them, and what it heard is merged into a draft of the settings.
/// </summary>
internal static partial class ChatRunner
{
    /// <summary>The model is told to answer in at most two short sentences.</summary>
    internal const int MaxSentences = 2;

    /// <summary>
    /// Plays every chat <paramref name="runs"/> times in a row before moving on to the next. One chat is one observation:
    /// its latency and tokens cover all the turns. The client must have retries off, so that every call is exactly one request against the quota.
    /// </summary>
    public static Task<ModelRun> RunAsync(
        string model,
        OpenRouterClient client,
        IReadOnlyList<ChatCase> cases,
        int runs,
        TextWriter log,
        CancellationToken cancellationToken,
        Pacer? pacer = null) =>
        Runner.RunAllAsync(model, cases, runs, log, cancellationToken, (c, run, token) => PlayAsync(model, client, c, run, pacer, token));

    private static async Task<(Observation Observation, string? Stop)> PlayAsync(
        string model, OpenRouterClient client, ChatCase c, int run, Pacer? pacer, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var history = new List<ChatTurn>();
        var draft = new SettingsDraft();
        var failures = new List<string>();
        int prompt = 0, output = 0, thoughts = 0;
        var turn = 0;

        try
        {
            for (; turn < c.Turns.Length; turn++)
            {
                if (pacer is not null)
                {
                    // Moving the start forward keeps the wait out of the chat's latency
                    started += Runner.Ticks(await pacer.WaitAsync(cancellationToken));
                }

                history.Add(new ChatTurn(true, c.Turns[turn]));
                var result = await client.ChatWithUsageAsync(history, draft, cancellationToken);

                history.Add(new ChatTurn(false, result.Reply.Raw));
                draft = draft.Merge(result.Reply.Settings);
                prompt += result.PromptTokens;
                output += result.OutputTokens;
                thoughts += result.ThoughtTokens;

                var sentences = Sentences(result.Reply.Text);
                if (sentences > MaxSentences)
                {
                    failures.Add($"reply {turn + 1} has {sentences} sentences, wanted at most {MaxSentences}");
                }
            }
        }
        catch (HttpRequestException e)
        {
            return (Runner.Failed(model, c.Id, run, started, $"turn {turn + 1}: {Runner.NetworkError(e)}"), Runner.StopReason(e));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (Runner.Failed(model, c.Id, run, started, $"turn {turn + 1}: timed out"), null);
        }
        catch (InvalidOperationException e)
        {
            // The answer had no reply to show, which in the game fails the turn
            return (Runner.Failed(model, c.Id, run, started, $"turn {turn + 1}: {e.Message}"), null);
        }

        // What the game would start with if the player pressed play now
        var settings = draft.ToSettings();
        failures.AddRange(Checks.Failures(c.ToEvalCase(), settings));
        if (c.Settled is { } wanted && draft.SettledCount != wanted)
        {
            failures.Add($"settled {draft.SettledCount} topic(s), wanted {wanted}");
        }

        return (new Observation(model, c.Id, run, Runner.Elapsed(started), prompt, output, thoughts, settings, failures.ToArray(), null), null);
    }

    /// <summary>Counts the ends of sentences. A reply without any punctuation is one sentence.</summary>
    internal static int Sentences(string text) => Math.Max(1, SentenceEnd().Count(text));

    [GeneratedRegex(@"[.!?]+(\s|$)")]
    private static partial Regex SentenceEnd();
}
