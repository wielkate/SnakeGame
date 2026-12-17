using System.Text.RegularExpressions;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>Asks the model for its next answer, given the whole chat so far.</summary>
internal delegate Task<ChatReply> ChatFunc(IReadOnlyList<ChatTurn> history, SettingsDraft settled, CancellationToken cancellationToken);

/// <summary>What came of one message: the reply to show, or the reason it failed.</summary>
internal readonly record struct Turn(string? Reply, string? Error)
{
    internal bool Failed => Error != null;
}

/// <summary>
/// The setup chat without any screen: what was said, what is settled, and what the model may claim.
/// The text chat and the voice chat both run on it.
/// </summary>
internal sealed class ChatSession(ChatFunc chat)
{
    internal const int MaxLength = 300;
    internal const string Greeting = "Hey there! What's on your mind?";

    /// <summary>An error message as a sentence, so more text can follow it.</summary>
    internal static string Sentence(string? text)
    {
        var trimmed = (text ?? "").Trim().Trim('"');
        return trimmed.Length == 0 || trimmed[^1] is '.' or '!' or '?' ? trimmed : trimmed + ".";
    }

    private static readonly Regex ClaimsDone = new(@"\b(ready|everything('s| is) set|all set|good to go)\b", RegexOptions.IgnoreCase);

    private readonly List<ChatTurn> history = new();

    internal SettingsDraft Draft { get; private set; } = new();

    internal bool Ready => Draft.SettledCount == SettingsDraft.TopicCount;

    /// <summary>
    /// Sends the player's message and returns the answer. A failure is returned, not thrown, and the message is
    /// forgotten so the player can say it again. A cancelled call forgets it too and throws.
    /// </summary>
    internal async Task<Turn> AskAsync(string message, CancellationToken cancellationToken = default)
    {
        var sent = message.Trim();
        if (sent.Length > MaxLength)
        {
            sent = sent[..MaxLength];
        }

        history.Add(new ChatTurn(true, sent));
        try
        {
            var reply = await chat(history, Draft, cancellationToken);
            history.Add(new ChatTurn(false, reply.Raw));
            Draft = Draft.Merge(reply.Settings);

            // The model is wrong about being done: the game knows what is still open
            var text = !Ready && ClaimsDone.IsMatch(reply.Text)
                ? $"Not quite done yet. Still open: {string.Join(", ", Draft.OpenTopics())}."
                : reply.Text;
            return new Turn(text, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            history.RemoveAt(history.Count - 1);
            throw;
        }
        catch (Exception e)
        {
            history.RemoveAt(history.Count - 1);
            return new Turn(null, e.Message);
        }
    }
}
