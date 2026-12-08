using SnakeGame.Core;

namespace SnakeGame.Tests;

public class GameSettingsTests
{
    [Fact]
    public void Reads_settings_wrapped_in_a_markdown_block()
    {
        var settings = GameSettings.Parse("""
            ```json
            { "snakeColor": "violet", "speed": "Slow", "boardHeight": 18 }
            ```
            """);

        Assert.Equal(SnakeColor.Violet, settings.SnakeColor);
        Assert.Equal(Speed.Slow, settings.Speed);
        Assert.Equal(18, settings.BoardHeight);
        Assert.Equal(25, settings.BoardWidth);
    }

    [Fact]
    public void Clamps_numbers_into_range()
    {
        var settings = GameSettings.Parse(
            """{ "boardHeight": 500, "boardWidth": -1, "fruitsNumber": 0, "obstaclesNumber": 99 }""");

        Assert.Equal(28, settings.BoardHeight);
        Assert.Equal(15, settings.BoardWidth);
        Assert.Equal(1, settings.FruitsNumber);
        Assert.Equal(10, settings.ObstaclesNumber);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Sorry, I cannot help with that.")]
    [InlineData("{ broken")]
    [InlineData("{ \"speed\": \"Warp\" }")]
    public void Falls_back_to_defaults_for_unreadable_answers(string? response)
    {
        Assert.Equal(new GameSettings(), GameSettings.Parse(response));
    }

    [Fact]
    public void Replaces_undefined_enum_numbers()
    {
        Assert.Equal(Speed.Fast, GameSettings.Parse("""{ "speed": 42 }""").Speed);
    }
}
