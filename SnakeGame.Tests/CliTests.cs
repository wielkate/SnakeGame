using SnakeGame.Core;

namespace SnakeGame.Tests;

public sealed class CliTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "snake-cli-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter output = new();
    private readonly StringWriter error = new();

    private ConfigStore Store => new(Path.Combine(folder, "config.toml"));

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

        foreach (var command in new[] { "play", "set", "config", "help" })
        {
            Assert.Contains($"  {command} ", output.ToString());
        }
        Assert.DoesNotContain("unset", output.ToString());
        Assert.Contains("snake-game play --ai-voice", output.ToString());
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
        Assert.Contains("--manual", text);
        Assert.Contains("--ai-typing", text);
        Assert.Contains("--ai-voice", text);
        Assert.Contains("--bench", text);
        foreach (var setting in Setting.All.Where(s => s.IsGame))
        {
            Assert.Contains($"--{setting.Name}", text);
        }
        Assert.DoesNotContain("--openrouter-api-key", text);
        Assert.Contains("--snake-color", text);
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
        Assert.Equal(0, await Run("set openrouter-api-key sk-or-v1-1234567890"));

        Assert.Equal("sk-or-v1-1234567890", Store.Load().OpenRouterKey);
        Assert.Contains("****7890", output.ToString());
        Assert.DoesNotContain("sk-or-v1", output.ToString());
    }

    [Fact]
    public async Task Setting_a_value_that_an_environment_variable_overrides_says_so()
    {
        await Run("set openrouter-model a/b", new() { ["OPENROUTER_MODEL"] = "c/d" });

        Assert.Contains("OPENROUTER_MODEL", output.ToString());
        Assert.Equal("a/b", Store.Load().OpenRouterModel);
    }

    [Theory]
    [InlineData("set speed turbo", "speed must be one of")]
    [InlineData("set height 99", "height must be a number from 15 to 28")]
    [InlineData("set nothing 1", "Unknown setting 'nothing'")]
    [InlineData("set openrouter-model", "openrouter-model needs a value")]
    [InlineData("set speed fast extra", "Usage: snake-game set")]
    [InlineData("unset speed", "Unknown command 'unset'")]
    [InlineData("config extra", "Usage: snake-game config")]
    [InlineData("frobnicate", "Unknown command 'frobnicate'")]
    [InlineData("help frobnicate", "No help for 'frobnicate'")]
    public async Task A_wrong_command_line_says_what_is_wrong_and_exits_with_2(string commandLine, string message)
    {
        Assert.Equal(2, await Run(commandLine));

        Assert.Contains(message, error.ToString());
        Assert.False(File.Exists(Store.Path), "a refused command must not write the config file");
    }

    [Fact]
    public async Task Config_shows_where_each_value_comes_from_and_hides_keys()
    {
        await Run("set openrouter-api-key sk-or-v1-1234567890");
        await Run("set speed slow");
        output.GetStringBuilder().Clear();

        Assert.Equal(0, await Run("config", new() { ["OPENROUTER_MODEL"] = "x/y" }));

        var lines = output.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        Assert.Contains(Store.Path, lines[0]);
        Assert.Matches(@"openrouter-api-key\s+\*\*\*\*7890\s+config", string.Join('\n', lines));
        Assert.Matches(@"openrouter-model\s+x/y\s+env", string.Join('\n', lines));
        Assert.Matches(@"speed\s+slow\s+config", string.Join('\n', lines));
        Assert.Matches(@"fruits\s+5\s+config", string.Join('\n', lines));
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

        Assert.Contains("line 1", error.ToString());
        Assert.Equal("nope", File.ReadAllText(Store.Path));
    }

    [Theory]
    [InlineData("play --bogus 1", "Unknown option --bogus")]
    [InlineData("play --openrouter-api-key abc", "Unknown option --openrouter-api-key")]
    [InlineData("play --ai", "--ai needs a value")]
    [InlineData("play --manual --ai-voice", "Choose one")]
    [InlineData("play --ai-typing --ai-voice", "Choose one")]
    [InlineData("play --bench --ai-voice", "--manual only")]
    [InlineData("play --prompts reason,history", "--prompts goes with --bench")]
    [InlineData("play --bench --prompts reason", "--prompts takes two of")]
    [InlineData("play --bench --prompts reason,greedy", "--prompts takes two of")]
    [InlineData("play --bench --prompts history,history", "two different models or prompts")]
    [InlineData("play --snake red", "Unknown option --snake")]
    [InlineData("play --snake-color red", "--snake-color must be one of")]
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

        Assert.Contains("Usage: snake-game play", output.ToString());
    }

    [Fact]
    public async Task The_first_set_creates_the_file_with_the_defaults_in_four_parts()
    {
        Assert.Equal(0, await Run("set speed slow"));

        var text = File.ReadAllText(Store.Path);
        Assert.Contains("# global game settings", text);
        Assert.Contains("# API Keys", text);
        Assert.Contains("# models", text);
        Assert.Contains("# other", text);
        Assert.Contains("snake-color = \"green\"", text);
        Assert.Contains("fruits = 5", text);
        Assert.Contains("speed = \"slow\"", text);
    }

    [Fact]
    public async Task Config_does_not_create_the_file()
    {
        Assert.Equal(0, await Run("config"));

        Assert.False(File.Exists(Store.Path));
        Assert.Contains("not created yet", output.ToString());
        Assert.Matches(@"snake-color\s+green\s+default", output.ToString());
    }
}
