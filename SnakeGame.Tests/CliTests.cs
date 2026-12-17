using SnakeGame.Core;

namespace SnakeGame.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "snake-cli-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    private ConfigStore Store => new(Path.Combine(folder, "config.json"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private async Task<int> Run(string commandLine, Dictionary<string, string>? environment = null, string input = "")
    {
        var cli = new Cli(Store, output, error, new StringReader(input), name => environment?.GetValueOrDefault(name));
        return await cli.RunAsync(commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task No_command_shows_the_help_with_every_command_in_it()
    {
        Assert.Equal(0, await Run(""));

        foreach (var command in new[] { "play", "set", "unset", "config", "help" })
        {
            Assert.Contains($"  {command} ", output.ToString());
        }
    }

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    [InlineData("-h")]
    public async Task Help_has_several_spellings(string commandLine)
    {
        Assert.Equal(0, await Run(commandLine));
        Assert.Contains("Usage:", output.ToString());
    }

    [Fact]
    public async Task Play_help_lists_the_game_options_and_the_modes()
    {
        Assert.Equal(0, await Run("help play"));

        var text = output.ToString();
        Assert.Contains("--ai", text);
        Assert.Contains("--voice", text);
        Assert.Contains("--no-sound", text);
        foreach (var setting in Setting.All.Where(s => s.IsGame))
        {
            Assert.Contains($"--{setting.Name}", text);
        }
        Assert.DoesNotContain("--openrouter-key", text);
    }

    [Fact]
    public async Task Set_help_lists_every_name()
    {
        Assert.Equal(0, await Run("set"));

        foreach (var setting in Setting.All)
        {
            Assert.Contains(setting.Name, output.ToString());
        }
    }

    [Fact]
    public async Task Set_saves_a_value_and_shows_it()
    {
        Assert.Equal(0, await Run("set speed medium"));

        Assert.Equal(Speed.Medium, Store.Load().Speed);
        Assert.Contains("speed = medium", output.ToString());
        Assert.Contains(Store.Path, output.ToString());
    }

    [Fact]
    public async Task Set_keeps_what_was_saved_before()
    {
        await Run("set height 18");
        await Run("set fruits 2");

        var config = Store.Load();
        Assert.Equal(18, config.Height);
        Assert.Equal(2, config.Fruits);
    }

    [Fact]
    public async Task A_key_is_saved_whole_but_shown_hidden()
    {
        Assert.Equal(0, await Run("set openrouter-key sk-or-v1-1234567890"));

        Assert.Equal("sk-or-v1-1234567890", Store.Load().OpenRouterKey);
        Assert.Contains("****7890", output.ToString());
        Assert.DoesNotContain("sk-or-v1", output.ToString());
    }

    [Fact]
    public async Task Setting_a_value_that_an_environment_variable_overrides_says_so()
    {
        await Run("set model a/b", new() { ["OPENROUTER_MODEL"] = "c/d" });

        Assert.Contains("OPENROUTER_MODEL", output.ToString());
        Assert.Equal("a/b", Store.Load().Model);
    }

    [Theory]
    [InlineData("set speed turbo", "speed must be one of")]
    [InlineData("set height 99", "height must be a number from 15 to 28")]
    [InlineData("set nothing 1", "Unknown setting 'nothing'")]
    [InlineData("set model", "model needs a value")]
    [InlineData("set speed fast extra", "Usage: snake set")]
    [InlineData("unset nothing", "Unknown setting")]
    [InlineData("unset", "Usage: snake unset")]
    [InlineData("config extra", "Usage: snake config")]
    [InlineData("frobnicate", "Unknown command 'frobnicate'")]
    [InlineData("help frobnicate", "No help for 'frobnicate'")]
    public async Task A_wrong_command_line_says_what_is_wrong_and_exits_with_2(string commandLine, string message)
    {
        Assert.Equal(2, await Run(commandLine));

        Assert.Contains(message, error.ToString());
        Assert.False(File.Exists(Store.Path), "a refused command must not write the config file");
    }

    [Fact]
    public async Task Unset_forgets_values_and_keeps_the_rest()
    {
        await Run("set speed slow");
        await Run("set fruits 4");

        Assert.Equal(0, await Run("unset speed"));

        var config = Store.Load();
        Assert.Null(config.Speed);
        Assert.Equal(4, config.Fruits);
        Assert.Contains("Forgot speed", output.ToString());
    }

    [Fact]
    public async Task Config_shows_where_each_value_comes_from_and_hides_keys()
    {
        await Run("set openrouter-key sk-or-v1-1234567890");
        await Run("set speed slow");
        output.GetStringBuilder().Clear();

        Assert.Equal(0, await Run("config", new() { ["OPENROUTER_MODEL"] = "x/y" }));

        var lines = output.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Contains(Store.Path, lines[0]);
        Assert.Matches(@"openrouter-key\s+\*\*\*\*7890\s+config", string.Join('\n', lines));
        Assert.Matches(@"model\s+x/y\s+env", string.Join('\n', lines));
        Assert.Matches(@"speed\s+slow\s+config", string.Join('\n', lines));
        Assert.Matches(@"fruits\s+5\s+default", string.Join('\n', lines));
        Assert.Matches(@"microphone\s+-\s+not set", string.Join('\n', lines));
        Assert.DoesNotContain("sk-or-v1", output.ToString());
    }

    [Fact]
    public async Task Config_path_prints_only_the_path()
    {
        Assert.Equal(0, await Run("config path"));

        Assert.Equal(Store.Path, output.ToString().Trim());
    }

    [Fact]
    public async Task A_broken_config_file_is_reported_and_not_overwritten()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Store.Path, "nope");

        Assert.Equal(1, await Run("set speed fast"));

        Assert.Contains("Cannot read", error.ToString());
        Assert.Equal("nope", File.ReadAllText(Store.Path));
    }

    [Theory]
    [InlineData("play --bogus 1", "Unknown option --bogus")]
    [InlineData("play --openrouter-key abc", "Unknown option --openrouter-key")]
    [InlineData("play --ai --voice", "Choose one")]
    [InlineData("play --speed turbo", "--speed must be one of")]
    [InlineData("play --fruits 12", "--fruits must be a number from 1 to 9")]
    [InlineData("play extra", "Unexpected 'extra'")]
    [InlineData("play --speed", "--speed needs a value")]
    public async Task Play_refuses_a_wrong_command_line_before_it_starts(string commandLine, string message)
    {
        Assert.Equal(2, await Run(commandLine));

        Assert.Contains(message, error.ToString());
    }

    [Fact]
    public async Task Play_help_does_not_start_a_game()
    {
        Assert.Equal(0, await Run("play --help"));

        Assert.Contains("Usage: snake play", output.ToString());
    }
}
