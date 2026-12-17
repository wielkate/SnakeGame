using SnakeGame.Core;

namespace SnakeGame.Tests;

public class SettingTests
{
    private static AppConfig Set(string name, string? value) => Setting.Find(name)!.Apply(new AppConfig(), value);

    [Fact]
    public void Names_are_unique_and_found_ignoring_case()
    {
        Assert.Equal(Setting.All.Count, Setting.All.Select(s => s.Name).Distinct().Count());
        Assert.Same(Setting.Find("speed"), Setting.Find("SPEED"));
        Assert.Null(Setting.Find("nope"));
    }

    [Fact]
    public void Choices_are_read_ignoring_case()
    {
        Assert.Equal(Speed.Medium, Set("speed", "Medium").Speed);
        Assert.Equal(SnakeColor.Violet, Set("snake", "VIOLET").Snake);
        Assert.Equal(BoardStyle.Bright, Set("board", "bright").Board);
    }

    [Theory]
    [InlineData("speed", "turbo")]
    [InlineData("speed", "1")]
    [InlineData("snake", "red")]
    [InlineData("board", "")]
    [InlineData("height", "14")]
    [InlineData("height", "29")]
    [InlineData("width", "abc")]
    [InlineData("fruits", "0")]
    [InlineData("obstacles", "11")]
    [InlineData("sound", "maybe")]
    public void A_bad_value_is_refused_with_the_name_in_the_message(string name, string value)
    {
        var error = Assert.Throws<ConfigException>(() => Set(name, value));

        Assert.StartsWith(name, error.Message);
    }

    [Theory]
    [InlineData("height", "15")]
    [InlineData("height", "28")]
    [InlineData("width", "26")]
    [InlineData("fruits", "9")]
    [InlineData("obstacles", "0")]
    public void The_ends_of_a_range_are_allowed(string name, string value)
    {
        Assert.Equal(value, Setting.Find(name)!.Get(Set(name, value)));
    }

    [Fact]
    public void Sound_takes_on_and_off()
    {
        Assert.True(Set("sound", "on").Sound);
        Assert.False(Set("sound", "off").Sound);
        Assert.Equal("off", Setting.Find("sound")!.Get(Set("sound", "no")));
    }

    [Fact]
    public void Null_forgets_a_value()
    {
        var config = Setting.Find("speed")!.Apply(Set("speed", "slow"), null);

        Assert.Null(config.Speed);
    }

    [Fact]
    public void Text_is_trimmed_and_cannot_be_blank()
    {
        Assert.Equal("a/b", Set("model", "  a/b ").Model);
        Assert.Throws<ConfigException>(() => Set("model", "  "));
    }

    [Fact]
    public void Only_the_keys_are_secret_and_only_the_game_settings_are_game_settings()
    {
        Assert.Equal(["openrouter-key", "elevenlabs-key"], Setting.All.Where(s => s.Secret).Select(s => s.Name));
        Assert.Equal(["speed", "snake", "board", "height", "width", "fruits", "obstacles"], Setting.All.Where(s => s.IsGame).Select(s => s.Name));
    }

    [Fact]
    public void A_key_shows_only_its_last_four_characters()
    {
        var key = Setting.Find("openrouter-key")!;

        Assert.Equal("****7890", Cli.Show(key, "sk-or-v1-1234567890"));
        Assert.Equal("****", Cli.Show(key, "short"));
        Assert.Equal("a/b", Cli.Show(Setting.Find("model")!, "a/b"));
    }
}
