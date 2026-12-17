using SnakeGame.Core;

namespace SnakeGame.Tests;

public sealed class ConfigTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "snake-tests-" + Guid.NewGuid().ToString("N"));

    private ConfigStore Store => new(Path.Combine(folder, "nested", "config.toml"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private void Write(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Store.Path)!);
        File.WriteAllText(Store.Path, text);
    }

    [Fact]
    public void A_missing_file_is_an_empty_config()
    {
        Assert.Equal(new AppConfig(), Store.Load());
    }

    [Fact]
    public void What_is_saved_is_read_back_and_the_folder_is_created()
    {
        var config = new AppConfig
        {
            OpenRouterKey = "k", ElevenLabsKey = "e", Speed = Speed.Slow, SnakeColor = SnakeColor.Violet, Board = BoardStyle.Bright,
            Height = 18, Width = 20, Fruits = 3, Obstacles = 0, Sound = false,
            OpenRouterModel = "a/b", OpenRouterSttModel = "stt", OpenRouterTtsModel = "tts", ElevenLabsSttModel = "es", ElevenLabsTtsModel = "et", ElevenLabsVoice = "v", Microphone = "mic \"1\"",
        };

        Store.Save(config);

        Assert.Equal(config, Store.Load());
    }

    [Fact]
    public void The_file_has_four_parts_and_reads_like_toml()
    {
        Store.Save(AppConfig.Defaults() with { OpenRouterKey = "sk-1" });

        var text = File.ReadAllText(Store.Path);
        var parts = new[] { "# global game settings", "# API Keys", "# models", "# other" }.Select(part => text.IndexOf(part, StringComparison.Ordinal)).ToList();
        Assert.All(parts, index => Assert.True(index >= 0));
        Assert.Equal(parts.Order().ToList(), parts);
        Assert.Contains("snake-color = \"green\"", text);
        Assert.Contains("board = \"dim\"", text);
        Assert.Contains("height = 20", text);
        Assert.Contains("fruits = 5", text);
        Assert.Contains("obstacles = 5", text);
        Assert.Contains("openrouter-api-key = \"sk-1\"", text);
        Assert.Contains("elevenlabs-api-key = \"\"", text);
        Assert.Contains("sound = true", text);
    }

    [Fact]
    public void Every_setting_is_in_the_part_it_belongs_to()
    {
        var text = ConfigStore.Template(AppConfig.Defaults());

        foreach (var setting in Setting.All)
        {
            var part = text.IndexOf("# " + setting.Section + "\n", StringComparison.Ordinal);
            var line = text.IndexOf("\n" + setting.Name + " = ", StringComparison.Ordinal);
            var next = Sections.All.Select(s => text.IndexOf("\n# " + s + "\n", StringComparison.Ordinal)).Where(i => i > part).DefaultIfEmpty(text.Length).Min();
            Assert.True(part >= 0 && line > part && line < next, setting.Name);
        }
    }

    [Fact]
    public void The_defaults_file_reads_back_as_the_defaults()
    {
        Store.Save(AppConfig.Defaults());

        Assert.Equal(AppConfig.Defaults(), Store.Load());
        Assert.Equal(new GameSettings(), Store.Load().GameDefaults());
    }

    [Fact]
    public void A_missing_file_is_created_with_the_defaults_on_first_use()
    {
        var config = Store.LoadOrCreate();

        Assert.True(File.Exists(Store.Path));
        Assert.Equal(AppConfig.Defaults(), config);
        Assert.Equal(AppConfig.Defaults(), Store.Load());
    }

    [Fact]
    public void Defaults_can_be_looked_at_without_creating_the_file()
    {
        Assert.Equal(AppConfig.Defaults(), Store.LoadOrDefaults());
        Assert.False(File.Exists(Store.Path));
    }

    [Fact]
    public void A_file_edited_by_hand_is_read_with_comments_spacing_and_bare_words()
    {
        Write("# my file\n" +
            "snake-color=GREEN   # shouting is fine\n" +
            "  speed = \"Medium\" # a comment\r\n" +
            "fruits = 7\n" +
            "sound = false\n" +
            "openrouter-model = \"a/b # not a comment\"\n" +
            "microphone = \"\"\n");

        var config = Store.Load();

        Assert.Equal(SnakeColor.Green, config.SnakeColor);
        Assert.Equal(Speed.Medium, config.Speed);
        Assert.Equal(7, config.Fruits);
        Assert.False(config.Sound);
        Assert.Equal("a/b # not a comment", config.OpenRouterModel);
        Assert.Null(config.Microphone);
    }

    [Theory]
    [InlineData("nope", "line 1", "expected name = value")]
    [InlineData("# fine\nspeed = turbo", "line 2", "speed must be one of")]
    [InlineData("fruits = 99", "line 1", "fruits must be a number from 1 to 9")]
    [InlineData("colour = \"red\"", "line 1", "unknown setting 'colour'")]
    [InlineData("snake = \"green\"", "line 1", "unknown setting 'snake'")]
    [InlineData("openrouter-model = \"abc", "line 1", "no closing quote")]
    [InlineData("speed = \"fast\" extra", "line 1", "unexpected")]
    public void A_wrong_line_is_an_error_that_names_the_line_and_the_file_is_left_alone(string text, string line, string problem)
    {
        Write(text);

        var error = Assert.Throws<ConfigException>(() => Store.Load());

        Assert.Contains(Store.Path, error.Message);
        Assert.Contains(line, error.Message);
        Assert.Contains(problem, error.Message);
        Assert.Equal(text, File.ReadAllText(Store.Path));
    }

    [Fact]
    public void Saving_into_a_file_keeps_its_comments_order_and_unrelated_lines_and_changes_only_the_values()
    {
        Store.Save(AppConfig.Defaults());
        var edited = File.ReadAllText(Store.Path).Replace("# models", "# my models, my words");
        Write(edited);

        Store.Save(Store.Load() with { Speed = Speed.Slow, OpenRouterTtsModel = "voice/x" });

        var text = File.ReadAllText(Store.Path);
        Assert.Contains("# my models, my words", text);
        Assert.Contains("speed = \"slow\"", text);
        Assert.Contains("openrouter-tts-model = \"voice/x\"", text);
        Assert.Equal(edited.Split('\n').Length, text.Split('\n').Length);
        Assert.Equal(AppConfig.Defaults() with { Speed = Speed.Slow, OpenRouterTtsModel = "voice/x" }, Store.Load());
    }

    [Fact]
    public void A_setting_missing_from_an_old_file_is_added_to_its_part()
    {
        Write("# global game settings\nspeed = \"fast\"\n\n# models\nopenrouter-model = \"a/b\"\n");

        Store.Save(Store.Load() with { Fruits = 4, ElevenLabsSttModel = "s" });

        var text = File.ReadAllText(Store.Path);
        Assert.True(text.IndexOf("fruits = 4", StringComparison.Ordinal) < text.IndexOf("# models", StringComparison.Ordinal));
        Assert.True(text.IndexOf("elevenlabs-stt-model = \"s\"", StringComparison.Ordinal) > text.IndexOf("# models", StringComparison.Ordinal));
        Assert.Equal(4, Store.Load().Fruits);
        Assert.Equal("s", Store.Load().ElevenLabsSttModel);
    }

    [Fact]
    public void Every_model_has_a_default_in_a_new_file()
    {
        var config = AppConfig.Defaults();

        foreach (var setting in Setting.All.Where(s => s.Section == Sections.Models))
        {
            Assert.False(string.IsNullOrWhiteSpace(setting.Get(config)), $"{setting.Name} has no default");
        }
        var text = ConfigStore.Template(config);
        Assert.Contains($"openrouter-stt-model = \"{OpenRouterAudioClient.DefaultTranscriptionModel}\"", text);
        Assert.Contains($"elevenlabs-tts-model = \"{ElevenLabsClient.DefaultSpeechModel}\"", text);
    }

    [Fact]
    public void The_old_shared_speech_model_lines_do_not_stop_the_file_from_loading()
    {
        Write("# models\nopenrouter-model = \"a/b\"\nstt-model = \"\"\ntts-model = \"x\"\n");

        var config = Store.Load();

        Assert.Equal("a/b", config.OpenRouterModel);
        Assert.Null(config.OpenRouterSttModel);
    }

    [Fact]
    public void A_file_with_keys_is_private_to_its_owner()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        Store.Save(new AppConfig { OpenRouterKey = "secret" });

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Store.Path));
    }

    [Fact]
    public void Game_defaults_fill_the_gaps_with_the_games_own_and_stay_in_range()
    {
        var defaults = new AppConfig { Speed = Speed.Slow, Fruits = 2 }.GameDefaults();

        Assert.Equal(Speed.Slow, defaults.Speed);
        Assert.Equal(2, defaults.FruitsNumber);
        Assert.Equal(new GameSettings().BoardWidth, defaults.BoardWidth);
        Assert.Equal(new GameSettings().SnakeColor, defaults.SnakeColor);
    }

    [Fact]
    public void SNAKE_CONFIG_decides_where_the_file_is()
    {
        var before = Environment.GetEnvironmentVariable("SNAKE_CONFIG");
        try
        {
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", "/somewhere/else.toml");
            Assert.Equal("/somewhere/else.toml", ConfigStore.Default().Path);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", before);
        }
    }

    [Fact]
    public void The_default_file_is_called_config_toml()
    {
        var before = Environment.GetEnvironmentVariable("SNAKE_CONFIG");
        try
        {
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", null);
            Assert.EndsWith("config.toml", ConfigStore.Default().Path);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", before);
        }
    }
}
