using SnakeGame.Core;

namespace SnakeGame.Tests;

public class TextChatTests
{
    private static readonly GameSettings MyDefaults = new() { Speed = Speed.Slow, FruitsNumber = 3, BoardWidth = 16 };

    private static ChatReply Reply(string text, SettingsDraft? settings = null) => new(text, settings ?? new SettingsDraft(), "{}");

    private static async Task<(GameSettings? Settings, string Output)> Chat(string typed, Func<int, ChatReply> answers)
    {
        var calls = 0;
        var session = new ChatSession((_, _, _) => Task.FromResult(answers(++calls)));
        var output = new StringWriter();
        var settings = await new TextChat(session, MyDefaults, new StringReader(typed), output, color: false).RunAsync();
        return (settings, output.ToString());
    }

    [Fact]
    public async Task An_empty_line_plays_with_what_is_settled_and_the_defaults_for_the_rest()
    {
        var (settings, output) = await Chat("a violet one\n\n", _ => Reply("Violet!", new SettingsDraft { SnakeColor = SnakeColor.Violet }));

        Assert.Equal(SnakeColor.Violet, settings!.SnakeColor);
        Assert.Equal(Speed.Slow, settings.Speed);
        Assert.Equal(3, settings.FruitsNumber);
        Assert.Contains("snake> Hey there!", output);
        Assert.Contains("snake> Violet!", output);
        Assert.Contains("1 of 6 set", output);
    }

    [Fact]
    public async Task Nothing_settled_means_the_defaults()
    {
        var (settings, output) = await Chat("\n", _ => throw new InvalidOperationException("the model is not asked"));

        Assert.Equal(MyDefaults.Normalize(), settings);
        Assert.Contains("defaults", output);
    }

    [Fact]
    public async Task The_game_starts_by_itself_when_the_sixth_topic_is_settled()
    {
        var all = new SettingsDraft
        {
            Speed = Speed.Fast, SnakeColor = SnakeColor.White, BoardColor = BoardStyle.Bright,
            FruitsNumber = 9, BoardHeight = 28, BoardWidth = 26, ObstaclesNumber = 0,
        };

        var (settings, output) = await Chat("everything\nthis line is never read\n", _ => Reply("All set.", all));

        Assert.Equal(Speed.Fast, settings!.Speed);
        Assert.Equal(26, settings.BoardWidth);
        Assert.Contains("Everything is settled", output);
        Assert.DoesNotContain("never read", output);
    }

    [Theory]
    [InlineData("/quit\n")]
    [InlineData("/exit\n")]
    [InlineData("")]
    public async Task Quitting_or_closing_the_input_gives_no_game(string typed)
    {
        var (settings, _) = await Chat(typed, _ => Reply("x"));

        Assert.Null(settings);
    }

    [Fact]
    public async Task A_failure_is_shown_and_the_chat_goes_on()
    {
        var (settings, output) = await Chat("fast\nfast again\n\n", call => call == 1
            ? throw new HttpRequestException("HTTP 429: slow down")
            : Reply("Fast.", new SettingsDraft { Speed = Speed.Fast }));

        Assert.Contains("AI setup failed: HTTP 429: slow down. Say it again", output);
        Assert.Equal(Speed.Fast, settings!.Speed);
    }

    [Fact]
    public async Task Without_color_no_escape_codes_are_written()
    {
        var (_, output) = await Chat("hi\n\n", _ => Reply("Hello."));

        // Ordinal: a culture-sensitive search treats the control character as ignorable and "finds" it anywhere
        Assert.False(output.Contains('\u001b'));
    }
}
