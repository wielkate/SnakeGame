using SnakeGame.Core;

namespace SnakeGame.Tests;

public class ServicesTests
{
    private static Services With(AppConfig config, Dictionary<string, string>? environment = null) =>
        new(config, name => environment?.GetValueOrDefault(name));

    [Fact]
    public void The_config_file_is_used_when_there_is_no_environment_variable()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file", OpenRouterModel = "a/b" });

        Assert.Equal(("from-file", "config"), services.Lookup("openrouter-api-key"));
        Assert.Equal("a/b", services.Model);
        Assert.True(services.HasChatKey);
    }

    [Fact]
    public void An_environment_variable_wins_over_the_config_file()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file" }, new() { ["OPENROUTER_API_KEY"] = " from-env " });

        Assert.Equal(("from-env", "env"), services.Lookup("openrouter-api-key"));
    }

    [Fact]
    public void A_blank_environment_variable_does_not_hide_the_config_file()
    {
        var services = With(new AppConfig { OpenRouterKey = "from-file" }, new() { ["OPENROUTER_API_KEY"] = "  " });

        Assert.Equal(("from-file", "config"), services.Lookup("openrouter-api-key"));
    }

    [Fact]
    public void Nothing_set_means_no_key_and_the_default_model()
    {
        var services = With(new AppConfig());

        Assert.Null(services.Lookup("openrouter-api-key"));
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

        Assert.Contains("snake-game set openrouter-api-key", error.Message);
    }

    [Fact]
    public void Speech_without_any_key_tells_the_player_what_to_run()
    {
        var error = Assert.Throws<InvalidOperationException>(() => With(new AppConfig()).Speech());

        Assert.Contains("snake-game set", error.Message);
    }

    [Fact]
    public void The_speech_models_come_from_the_config_for_either_voice()
    {
        var eleven = With(new AppConfig { ElevenLabsKey = "e", ElevenLabsSttModel = "stt-x", ElevenLabsTtsModel = "tts-x" });
        var open = With(new AppConfig { OpenRouterKey = "o", OpenRouterSttModel = "stt-y", OpenRouterTtsModel = "tts-y" });

        Assert.Equal(("stt-x", "config"), eleven.Lookup("elevenlabs-stt-model"));
        Assert.Equal(("tts-y", "config"), open.Lookup("openrouter-tts-model"));
        Assert.IsType<ElevenLabsClient>(eleven.Speech());
        Assert.IsType<OpenRouterAudioClient>(open.Speech());
    }

    [Fact]
    public void An_environment_variable_sets_a_speech_model()
    {
        var services = With(new AppConfig { OpenRouterSttModel = "from-file" }, new() { ["OPENROUTER_STT_MODEL"] = "from-env" });

        Assert.Equal(("from-env", "env"), services.Lookup("openrouter-stt-model"));
    }
}
