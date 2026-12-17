using SnakeGame.Core;

namespace SnakeGame.Tests;

public class ChatSessionTests
{
    private static ChatReply Reply(string text, SettingsDraft? settings = null) =>
        new(text, settings ?? new SettingsDraft(), "{\"reply\":\"" + text + "\"}");

    private static ChatSession Session(Func<IReadOnlyList<ChatTurn>, SettingsDraft, ChatReply> answer, List<IReadOnlyList<ChatTurn>>? seen = null) =>
        new((history, settled, _) =>
        {
            seen?.Add(history.ToList());
            return Task.FromResult(answer(history, settled));
        });

    private static readonly SettingsDraft Everything = new()
    {
        Speed = Speed.Fast, SnakeColor = SnakeColor.Green, BoardColor = BoardStyle.Dim,
        FruitsNumber = 1, BoardHeight = 20, ObstaclesNumber = 0,
    };

    [Fact]
    public async Task Settings_the_model_heard_are_merged_into_the_draft()
    {
        var session = Session((_, _) => Reply("Fast it is.", new SettingsDraft { Speed = Speed.Fast }));

        var turn = await session.AskAsync("fast please");

        Assert.Equal("Fast it is.", turn.Reply);
        Assert.False(turn.Failed);
        Assert.Equal(Speed.Fast, session.Draft.Speed);
        Assert.Equal(1, session.Draft.SettledCount);
        Assert.False(session.Ready);
    }

    [Fact]
    public async Task The_whole_chat_goes_to_the_model_each_time_as_the_model_wrote_it()
    {
        var seen = new List<IReadOnlyList<ChatTurn>>();
        var session = Session((_, _) => Reply("ok"), seen);

        await session.AskAsync("one");
        await session.AskAsync("two");

        Assert.Equal(["one"], seen[0].Select(t => t.Text));
        Assert.Equal(["one", "{\"reply\":\"ok\"}", "two"], seen[1].Select(t => t.Text));
        Assert.Equal([true, false, true], seen[1].Select(t => t.FromPlayer));
    }

    [Fact]
    public async Task The_model_is_told_what_is_settled()
    {
        SettingsDraft? told = null;
        var session = Session((_, settled) =>
        {
            told = settled;
            return Reply("ok", new SettingsDraft { Speed = Speed.Slow });
        });

        await session.AskAsync("slow");
        await session.AskAsync("more");

        Assert.Equal(Speed.Slow, told!.Speed);
    }

    [Fact]
    public async Task A_failure_is_returned_and_the_message_is_forgotten()
    {
        var calls = 0;
        var seen = new List<IReadOnlyList<ChatTurn>>();
        var session = new ChatSession((history, _, _) =>
        {
            seen.Add(history.ToList());
            return ++calls == 1 ? throw new HttpRequestException("HTTP 401: bad key") : Task.FromResult(Reply("ok"));
        });

        var failed = await session.AskAsync("hello");
        var retried = await session.AskAsync("hello again");

        Assert.True(failed.Failed);
        Assert.Contains("bad key", failed.Error);
        Assert.Null(failed.Reply);
        Assert.Equal("ok", retried.Reply);
        Assert.Equal(["hello again"], seen[1].Select(t => t.Text));
    }

    [Fact]
    public async Task A_cancelled_call_throws_and_forgets_the_message()
    {
        using var cancellation = new CancellationTokenSource();
        var seen = new List<IReadOnlyList<ChatTurn>>();
        var session = new ChatSession(async (history, _, token) =>
        {
            seen.Add(history.ToList());
            if (seen.Count > 1)
            {
                return Reply("ok");
            }
            cancellation.Cancel();
            await Task.Delay(Timeout.Infinite, token);
            return Reply("never");
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => session.AskAsync("hello", cancellation.Token));

        Assert.Single(seen);
        await session.AskAsync("again");
        Assert.Equal(["again"], seen[^1].Select(t => t.Text));
    }

    [Theory]
    [InlineData("Great, the game is ready!")]
    [InlineData("Everything is set.")]
    [InlineData("All set, good to go")]
    public async Task A_model_that_claims_it_is_done_too_early_is_corrected_by_the_game(string claim)
    {
        var session = Session((_, _) => Reply(claim, new SettingsDraft { Speed = Speed.Fast }));

        var turn = await session.AskAsync("fast");

        Assert.StartsWith("Not quite done yet. Still open:", turn.Reply);
        Assert.Contains("snake color", turn.Reply);
        Assert.DoesNotContain("speed", turn.Reply);
    }

    [Fact]
    public async Task When_everything_is_settled_the_claim_stands()
    {
        var session = Session((_, _) => Reply("All set, good luck!", Everything));

        var turn = await session.AskAsync("whatever you like");

        Assert.Equal("All set, good luck!", turn.Reply);
        Assert.True(session.Ready);
    }

    [Fact]
    public async Task A_long_message_is_cut()
    {
        var seen = new List<IReadOnlyList<ChatTurn>>();
        var session = Session((_, _) => Reply("ok"), seen);

        await session.AskAsync(new string('x', 1000));

        Assert.Equal(ChatSession.MaxLength, seen[0][0].Text.Length);
    }

    [Theory]
    [InlineData("HTTP 401: bad key", "HTTP 401: bad key.")]
    [InlineData("Done.", "Done.")]
    [InlineData("Is it?", "Is it?")]
    [InlineData("tunnel failed with '403'.\"", "tunnel failed with '403'.")]
    [InlineData("", "")]
    public void An_error_becomes_a_sentence(string error, string expected)
    {
        Assert.Equal(expected, ChatSession.Sentence(error));
    }
}
