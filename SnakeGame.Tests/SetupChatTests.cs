using System.Net;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Tests;

public class SetupChatTests
{
    private sealed class FakeHandler(string answer) : HttpMessageHandler
    {
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(
                    new { choices = new[] { new { message = new { role = "assistant", content = answer } } } })),
            };
        }
    }

    [Fact]
    public async Task Sends_the_whole_chat_with_who_said_what()
    {
        var handler = new FakeHandler("""{ "reply": "Huge it is.", "boardHeight": 28, "boardWidth": 26 }""");
        var client = new OpenRouterClient(new HttpClient(handler), "key");

        var reply = await client.ChatAsync([new(true, "fast snake"), new(false, "How big?"), new(true, "huge")]);

        using var body = JsonDocument.Parse(handler.Body);
        var messages = body.RootElement.GetProperty("messages").EnumerateArray().ToList();
        Assert.Equal(["system", "user", "assistant", "user"], messages.Select(m => m.GetProperty("role").GetString()));
        Assert.Equal("huge", messages[3].GetProperty("content").GetString());
        Assert.Equal("Huge it is.", reply.Text);
        Assert.Equal(1, reply.Settings.SettledCount);
    }

    [Fact]
    public void Tells_the_model_what_is_settled_and_what_is_open()
    {
        var draft = new SettingsDraft { Speed = Speed.Fast, SnakeColor = SnakeColor.Violet };

        var text = draft.Describe();

        Assert.Contains("speed Fast", text);
        Assert.Contains("snake color Violet", text);
        Assert.Contains("Still open: board style, number of fruits, board size, number of obstacles", text);
        Assert.Contains("Still open: nothing", new SettingsDraft
        {
            Speed = Speed.Slow, SnakeColor = SnakeColor.White, BoardColor = BoardStyle.Dim,
            FruitsNumber = 1, BoardHeight = 15, ObstaclesNumber = 0,
        }.Describe());
    }

    [Fact]
    public async Task Sends_the_limits_and_the_settled_topics_as_the_instructions()
    {
        var handler = new FakeHandler("""{ "reply": "ok" }""");
        var client = new OpenRouterClient(new HttpClient(handler), "key");

        await client.ChatAsync([new(true, "smallest board")], new SettingsDraft { Speed = Speed.Fast });

        using var body = JsonDocument.Parse(handler.Body);
        var system = body.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Assert.Contains($"smallest board is {GameSettings.HeightRange.Min} by {GameSettings.WidthRange.Min}", system);
        Assert.Contains("Settled so far: speed Fast", system);
    }

    [Fact]
    public void Settings_written_into_the_reply_are_used_and_cut_out()
    {
        var reply = ChatReply.Parse("""{ "reply": "You'll get 9 fruits and zero obstacles! (fruitsNumber: 9, obstaclesNumber: 0) Pick a board." }""");

        Assert.Equal(9, reply.Settings.FruitsNumber);
        Assert.Equal(0, reply.Settings.ObstaclesNumber);
        Assert.Equal("You'll get 9 fruits and zero obstacles! Pick a board.", reply.Text);
    }

    [Fact]
    public void Later_answers_change_only_what_they_mention()
    {
        var first = ChatReply.Parse("""{ "reply": "ok", "speed": "Slow", "obstaclesNumber": 0 }""").Settings;
        var second = ChatReply.Parse("""{ "reply": "ok", "speed": "Medium", "fruitsNumber": 50 }""").Settings;

        var draft = first.Merge(second);
        var settings = draft.ToSettings();

        Assert.Equal(3, draft.SettledCount);
        Assert.Equal(Speed.Medium, settings.Speed);
        Assert.Equal(0, settings.ObstaclesNumber);
        Assert.Equal(9, settings.FruitsNumber);
        Assert.Equal(new GameSettings().BoardWidth, settings.BoardWidth);
    }

    [Fact]
    public void Keeps_control_characters_out_of_the_reply() =>
        Assert.Equal("a [31mb", ChatReply.Parse("""{ "reply": "a\n\u001b[31mb" }""").Text.Replace("  ", " "));

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{ "speed": "Slow" }""")]
    [InlineData("""{ "reply": "  " }""")]
    [InlineData("""{ "reply": "ok", "speed": "Warp" }""")]
    public void Rejects_an_answer_it_cannot_show(string raw) =>
        Assert.Throws<InvalidOperationException>(() => ChatReply.Parse(raw));
}

public class SetupAnswerTests
{
    [Theory]
    [InlineData("Manually.", SetupAnswer.Manual)]
    [InlineData("I'll do it manual please", SetupAnswer.Manual)]
    [InlineData("Myself", SetupAnswer.Manual)]
    [InlineData("With AI by typing", SetupAnswer.AiText)]
    [InlineData("AI, text mode", SetupAnswer.AiText)]
    [InlineData("I want to type", SetupAnswer.AiText)]
    [InlineData("AI by voice", SetupAnswer.AiVoice)]
    [InlineData("let's talk", SetupAnswer.AiVoice)]
    [InlineData("With AI", SetupAnswer.AiVoice)]
    [InlineData("A.I.", SetupAnswer.AiVoice)]
    [InlineData("Manually, with AI by typing, or with AI by voice?", SetupAnswer.Unclear)]
    [InlineData("typing or voice", SetupAnswer.Unclear)]
    [InlineData("hmm", SetupAnswer.Unclear)]
    [InlineData("", SetupAnswer.Unclear)]
    public void Understands_the_answer(string said, SetupAnswer expected) =>
        Assert.Equal(expected, SetupAnswers.Parse(said));
}
