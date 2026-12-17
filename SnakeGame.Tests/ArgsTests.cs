namespace SnakeGame.Tests;

public class ArgsTests
{
    private static readonly IReadOnlySet<string> Flags = new HashSet<string> { "ai", "help" };

    [Fact]
    public void Splits_words_options_and_flags()
    {
        var args = Args.Parse(["set", "--speed", "fast", "--ai", "--height=20", "x"], Flags);

        Assert.Equal(["set", "x"], args.Positionals);
        Assert.Equal("fast", args.Options["speed"]);
        Assert.Equal("20", args.Options["height"]);
        Assert.Contains("ai", args.Flags);
    }

    [Fact]
    public void Option_names_ignore_case_and_the_last_one_wins()
    {
        var args = Args.Parse(["--Speed", "slow", "--speed", "fast"], Flags);

        Assert.Equal("fast", args.Options["speed"]);
    }

    [Fact]
    public void An_option_without_a_value_is_a_usage_error()
    {
        var error = Assert.Throws<UsageException>(() => Args.Parse(["--speed"], Flags));

        Assert.Contains("--speed", error.Message);
    }

    [Fact]
    public void A_value_may_contain_an_equals_sign()
    {
        var args = Args.Parse(["--model=a/b=c"], Flags);

        Assert.Equal("a/b=c", args.Options["model"]);
    }

    [Fact]
    public void Short_h_asks_for_help()
    {
        Assert.Contains("help", Args.Parse(["-h"], Flags).Flags);
    }
}
