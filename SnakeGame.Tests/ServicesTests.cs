using SnakeGame.Core;

namespace SnakeGame.Tests;

public class ServicesTests
{
    private static Services With(AppConfig config, Dictionary<string, string>? environment = null) =>
        new(config, name => environment?.GetValueOrDefault(name));

    [Fact]
    public void The_config_file_is_used_when_there_is_no_environment_variable()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file", Model = "a/b" });

        Assert.Equal(("from-file", "config"), services.Lookup("openrouter-key"));
        Assert.Equal("a/b", services.Model);
        Assert.True(services.HasChatKey);
    }

    [Fact]
    public void An_environment_variable_wins_over_the_config_file()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file" }, new() { ["OPENROUTER_API_KEY"] = " from-env " });

        Assert.Equal(("from-env", "env"), services.Lookup("openrouter-key"));
    }

    [Fact]
    public void A_blank_environment_variable_does_not_hide_the_config_file()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file" }, new() { ["OPENROUTER_API_KEY"] = "  " });

        Assert.Equal(("from-file", "config"), services.Lookup("openrouter-key"));
    }

    [Fact]
    public void Nothing_set_means_no_key_and_the_default_model()
    {
        var services = With(new AppConfig());

        Assert.Null(services.Lookup("openrouter-key"));
        Assert.False(services.HasChatKey);
        Assert.False(services.HasVoiceKey);
        Assert.Equal(OpenRouterClient.DefaultModel, services.Model);
    }

    [Fact]
    public void Either_key_is_enough_for_voice()
    {
        Assert.True(With(new AppConfig { OpenRouterKey = "k" }).HasVoiceKey);
        Assert.True(With(new AppConfig { ElevenLabsKey = "k" }).HasVoiceKey);
    }

    [Fact]
    public void ElevenLabs_is_used_when_its_key_is_set_and_OpenRouter_otherwise()
    {
        Assert.IsType<ElevenLabsClient>(With(new AppConfig { ElevenLabsKey = "e", OpenRouterKey = "o" }).Speech());
        Assert.IsType<OpenRouterAudioClient>(With(new AppConfig { OpenRouterKey = "o" }).Speech());
    }

    [Fact]
    public async Task Asking_without_a_key_tells_the_player_what_to_run()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => With(new AppConfig()).Chat([new(true, "hi")], new SettingsDraft(), default));

        Assert.Contains("snake set openrouter-key", error.Message);
    }

    [Fact]
    public void Speech_without_any_key_tells_the_player_what_to_run()
    {
        var error = Assert.Throws<InvalidOperationException>(() => With(new AppConfig()).Speech());

        Assert.Contains("snake set", error.Message);
    }
}
