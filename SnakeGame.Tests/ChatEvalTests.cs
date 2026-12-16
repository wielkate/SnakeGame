using System.Net;
using System.Text.Json;
using SnakeGame.Core;
using SnakeGame.Evals;

namespace SnakeGame.Tests;

public class ChatEvalTests
{
    // Answers the requests in order and repeats the last answer; remembers every chat it was sent as (role, text) pairs
    private sealed class Scripted(params Func<HttpResponseMessage>[] answers) : HttpMessageHandler
    {
        public List<List<(string Role, string Text)>> Chats { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Chats.Add(body.RootElement.GetProperty("messages").EnumerateArray()
                .Select(m => (m.GetProperty("role").GetString()!, m.GetProperty("content").GetString()!))
                .ToList());
            return answers[Math.Min(Chats.Count, answers.Length) - 1]();
        }
    }

    // The model's answer is JSON in the message content, as in the game
    private static Func<HttpResponseMessage> Says(string json, int prompt = 100, int output = 20, int thoughts = 5) =>
        () => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                choices = new[] { new { message = new { role = "assistant", content = json } } },
                usage = new
                {
                    prompt_tokens = prompt,
                    completion_tokens = output + thoughts,
                    completion_tokens_details = new { reasoning_tokens = thoughts },
                },
            })),
        };

    private static Func<HttpResponseMessage> Status(HttpStatusCode code) => () => new HttpResponseMessage(code);

    private static ChatCase Chat(string turns, string expect = "{}", string extra = "") =>
        ChatDataset.Parse($$"""{ "cases": [ { "id": "c", "category": "k", "turns": {{turns}}, "expect": {{expect}} {{extra}} } ] }""").Single();

    private static Task<ModelRun> Play(Scripted handler, int runs, params ChatCase[] cases)
    {
        var client = new OpenRouterClient(new HttpClient(handler), "key", "m", TimeSpan.Zero, attempts: 1);
        return ChatRunner.RunAsync("m", client, cases, runs, TextWriter.Null, CancellationToken.None);
    }

    [Fact]
    public async Task Sends_the_whole_chat_on_every_turn_with_the_answers_as_the_model_wrote_them()
    {
        const string first = """{ "reply": "Slow it is.", "speed": "Slow" }""";
        var handler = new Scripted(Says(first), Says("""{ "reply": "Violet, nice." }"""));

        await Play(handler, 1, Chat("""["slow snake", "violet"]"""));

        Assert.Equal(2, handler.Chats.Count);
        Assert.Equal(["system", "user"], handler.Chats[0].Select(m => m.Role));
        Assert.Equal(["system", "user", "assistant", "user"], handler.Chats[1].Select(m => m.Role));
        Assert.Equal(first, handler.Chats[1][2].Text);
        Assert.Equal("violet", handler.Chats[1][3].Text);
    }

    [Fact]
    public async Task One_chat_is_one_observation_with_the_tokens_and_the_settings_of_all_its_turns()
    {
        var handler = new Scripted(
            Says("""{ "reply": "Slow.", "speed": "Slow" }""", prompt: 100, output: 20, thoughts: 5),
            Says("""{ "reply": "Violet.", "snakeColor": "Violet" }""", prompt: 140, output: 25, thoughts: 0));

        var run = await Play(handler, 1, Chat("""["slow", "violet"]""", """{ "speed": "Slow", "snakeColor": "Violet" }""", """, "settled": 2"""));

        var seen = run.Observations.Single();
        Assert.True(seen.Passed);
        Assert.Equal((240, 45, 5), (seen.PromptTokens, seen.OutputTokens, seen.ThoughtTokens));
        Assert.Equal(Speed.Slow, seen.Settings!.Speed);
        Assert.Equal(SnakeColor.Violet, seen.Settings.SnakeColor);
        Assert.Null(run.StoppedBecause);
    }

    [Fact]
    public async Task A_later_answer_changes_only_what_it_mentions()
    {
        var handler = new Scripted(
            Says("""{ "reply": "Slow violet.", "speed": "Slow", "snakeColor": "Violet" }"""),
            Says("""{ "reply": "Fast then." , "speed": "Fast" }"""));

        var run = await Play(handler, 1, Chat("""["slow violet", "no, fast"]""", """{ "speed": "Fast", "snakeColor": "Violet" }""", """, "settled": 2"""));

        Assert.True(run.Observations.Single().Passed);
    }

    [Fact]
    public async Task Fails_a_chat_where_the_model_settled_a_topic_the_player_never_mentioned()
    {
        var handler = new Scripted(Says("""{ "reply": "Fast, green.", "speed": "Fast", "snakeColor": "Green" }"""));

        var run = await Play(handler, 1, Chat("""["fast"]""", """{ "speed": "Fast" }""", """, "settled": 1"""));

        var seen = run.Observations.Single();
        Assert.False(seen.Passed);
        Assert.Equal(["settled 2 topic(s), wanted 1"], seen.Failures);
    }

    [Fact]
    public async Task Fails_a_chat_that_ends_with_the_wrong_settings()
    {
        var handler = new Scripted(Says("""{ "reply": "Slow.", "speed": "Slow" }"""));

        var run = await Play(handler, 1, Chat("""["fast"]""", """{ "speed": "Fast" }"""));

        Assert.Equal(["speed is Slow, wanted Fast"], run.Observations.Single().Failures);
    }

    [Fact]
    public async Task Fails_a_reply_longer_than_two_sentences()
    {
        var handler = new Scripted(Says("""{ "reply": "Fast it is. Great choice! Anything else? Tell me more." }"""));

        var run = await Play(handler, 1, Chat("""["hi"]"""));

        Assert.Equal(["reply 1 has 4 sentences, wanted at most 2"], run.Observations.Single().Failures);
    }

    [Theory]
    [InlineData("Fast it is.", 1)]
    [InlineData("Fast it is. What board style?", 2)]
    [InlineData("Wow!! Really? Yes...", 3)]
    [InlineData("no punctuation", 1)]
    public void Counts_sentences_by_their_endings(string text, int expected) =>
        Assert.Equal(expected, ChatRunner.Sentences(text));

    [Fact]
    public async Task Asks_every_chat_all_its_runs_before_the_next_chat()
    {
        var handler = new Scripted(Says("""{ "reply": "ok" }"""));
        var one = ChatDataset.Parse(
            """{ "cases": [ { "id": "a", "category": "k", "turns": ["first"], "expect": {} }, { "id": "b", "category": "k", "turns": ["second"], "expect": {} } ] }""");

        await Play(handler, 2, [.. one]);

        Assert.Equal(["first", "first", "second", "second"], handler.Chats.Select(c => c[1].Text));
    }

    [Fact]
    public async Task Stops_asking_once_the_key_is_refused_and_says_which_turn_it_was()
    {
        var handler = new Scripted(Says("""{ "reply": "ok" }"""), Status(HttpStatusCode.Unauthorized));

        var run = await Play(handler, 1, Chat("""["one", "two", "three"]"""), Chat("""["again"]""").ToOther("d"));

        Assert.Equal(2, handler.Chats.Count);
        Assert.Equal("turn 2: HTTP 401", run.Observations.Single().Error);
        Assert.Contains("401", run.StoppedBecause!);
    }

    [Fact]
    public async Task An_answer_without_a_reply_only_fails_its_own_chat()
    {
        var handler = new Scripted(Says("""{ "speed": "Slow" }"""), Says("""{ "reply": "ok" }"""));
        var second = Chat("""["again"]""").ToOther("d");

        var run = await Play(handler, 1, Chat("""["one"]"""), second);

        Assert.Equal(2, run.Observations.Count);
        Assert.StartsWith("turn 1: ", run.Observations[0].Error);
        Assert.True(run.Observations[1].Passed);
        Assert.Null(run.StoppedBecause);
    }

    [Fact]
    public void The_shipped_chats_are_valid_and_cover_what_the_chat_evals_exist_for()
    {
        var shipped = ChatDataset.Load(Path.Combine(AppContext.BaseDirectory, "Chat", "chat-cases.json"));
        var categories = shipped.Select(c => c.Category).ToHashSet();

        Assert.True(shipped.Count >= 12);
        Assert.Contains(shipped, c => c.Turns.Length >= 6);
        foreach (var wanted in new[] { "gathering", "changes", "delegating", "unmentioned", "off-topic", "injection", "multilingual", "memory" })
        {
            Assert.Contains(wanted, categories);
        }
    }

    [Fact]
    public void Rejects_a_chat_file_that_cannot_be_used()
    {
        string Parse(string @case) =>
            Assert.Throws<InvalidDataException>(() => ChatDataset.Parse($$"""{ "cases": [ {{@case}} ] }""")).Message;

        Assert.Contains("'x'", Parse("""{ "id": "x", "category": "k", "turns": [], "expect": {} }"""));
        Assert.Contains("'x'", Parse("""{ "id": "x", "category": "k", "turns": ["hi", " "], "expect": {} }"""));
        Assert.Contains("'x'", Parse("""{ "id": "x", "category": "k", "turns": ["hi"], "expect": {}, "settled": 7 }"""));
        Assert.Contains("speeed", Parse("""{ "id": "x", "category": "k", "turns": ["hi"], "expect": { "speeed": "Slow" } }"""));
        Assert.Contains("'z'", Assert.Throws<InvalidDataException>(() => ChatDataset.Parse(
            """{ "cases": [ { "id": "z", "category": "k", "turns": ["a"], "expect": {} }, { "id": "z", "category": "k", "turns": ["b"], "expect": {} } ] }""")).Message);
    }
}

internal static class ChatCaseExtensions
{
    /// <summary>The same case under another id, so that two of them can be in one run.</summary>
    public static ChatCase ToOther(this ChatCase c, string id) => c with { Id = id };
}
