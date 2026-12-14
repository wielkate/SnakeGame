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
                    new { candidates = new[] { new { content = new { parts = new[] { new { text = answer } } } } } })),
            };
        }
    }

    [Fact]
    public async Task Sends_the_whole_chat_with_who_said_what()
    {
        var handler = new FakeHandler("""{ "reply": "Huge it is.", "boardHeight": 28, "boardWidth": 26 }""");
        var client = new GeminiClient(new HttpClient(handler), "key");

        var reply = await client.ChatAsync([new(true, "fast snake"), new(false, "How big?"), new(true, "huge")]);

        using var body = JsonDocument.Parse(handler.Body);
        var contents = body.RootElement.GetProperty("contents").EnumerateArray().ToList();
        Assert.Equal(["user", "model", "user"], contents.Select(c => c.GetProperty("role").GetString()));
        Assert.Equal("huge", contents[2].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal("Huge it is.", reply.Text);
        Assert.Equal(1, reply.Settings.SettledCount);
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
