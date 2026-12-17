using SnakeGame.Core;

namespace SnakeGame.Tests;

public sealed class ConfigTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "snake-tests-" + Guid.NewGuid().ToString("N"));

    private ConfigStore Store => new(Path.Combine(folder, "nested", "config.json"));

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_missing_file_is_an_empty_config()
    {
        Assert.Equal(new AppConfig(), Store.Load());
    }

    [Fact]
    public void What_is_saved_is_read_back_and_the_folder_is_created()
    {
        var config = new AppConfig { OpenRouterKey = "k", Speed = Speed.Slow, Height = 18, Sound = false };

        Store.Save(config);

        Assert.Equal(config, Store.Load());
    }

    [Fact]
    public void The_file_is_written_by_name_so_it_can_be_edited_by_hand()
    {
        Store.Save(new AppConfig { Speed = Speed.Medium, Snake = SnakeColor.Violet });

        var text = File.ReadAllText(Store.Path);
        Assert.Contains("\"speed\": \"Medium\"", text);
        Assert.Contains("\"snake\": \"Violet\"", text);
        Assert.DoesNotContain("openRouterKey", text);
    }

    [Fact]
    public void A_broken_file_is_an_error_and_is_left_alone()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Store.Path)!);
        File.WriteAllText(Store.Path, "{ not json");

        var error = Assert.Throws<ConfigException>(() => Store.Load());

        Assert.Contains(Store.Path, error.Message);
        Assert.Equal("{ not json", File.ReadAllText(Store.Path));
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
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", "/somewhere/else.json");
            Assert.Equal("/somewhere/else.json", ConfigStore.Default().Path);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SNAKE_CONFIG", before);
        }
    }
}
