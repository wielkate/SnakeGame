using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// Finds keys and models for the AI and voice features. An environment variable wins over the config file,
/// so a shell can override what <c>snake-game set</c> saved.
/// </summary>
internal sealed class Services(AppConfig config, Func<string, string?>? environment = null, string? voiceCache = null)
{
    // Said the same way every time, so their sound is kept. The AI's answers are not.
    private static readonly string[] FixedLines = [MenuVoice.Welcome, MenuVoice.Again, ChatSession.Greeting];

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly Func<string, string?> environment = environment ?? Environment.GetEnvironmentVariable;

    /// <summary>The value of a setting and where it came from ("env" or "config"), or null when it is not set.</summary>
    internal (string Value, string Source)? Lookup(string name)
    {
        var setting = Setting.Find(name) ?? throw new ArgumentException($"Unknown setting {name}.", nameof(name));
        if (setting.EnvVar != null && environment(setting.EnvVar) is { } fromEnvironment && !string.IsNullOrWhiteSpace(fromEnvironment))
        {
            return (fromEnvironment.Trim(), "env");
        }
        return setting.Get(config) is { } stored ? (stored, "config") : null;
    }

    internal string Model => Lookup("openrouter-model")?.Value ?? OpenRouterClient.DefaultModel;

    internal bool HasChatKey => Lookup("openrouter-api-key") != null;

    internal bool HasVoiceKey => Lookup("elevenlabs-api-key") != null || HasChatKey;

    /// <summary>Asks the model for the next answer of the setup chat.</summary>
    internal Task<ChatReply> Chat(IReadOnlyList<ChatTurn> history, SettingsDraft settled, CancellationToken cancellationToken)
    {
        var key = Lookup("openrouter-api-key")?.Value
            ?? throw new InvalidOperationException("No OpenRouter key. Run: snake-game set openrouter-api-key");
        return new OpenRouterClient(Http, key, Model).ChatAsync(history, settled, cancellationToken);
    }

    /// <summary>Where the sound of the fixed lines is kept: the user's local data folder.</summary>
    internal static string DefaultVoiceCache() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "snakegame", "voice-cache");

    /// <summary>ElevenLabs when its key is set, otherwise OpenRouter.</summary>
    internal ISpeechService Speech()
    {
        if (Lookup("elevenlabs-api-key")?.Value is { } eleven)
        {
            var model = Lookup("elevenlabs-tts-model")?.Value ?? ElevenLabsClient.DefaultSpeechModel;
            var voice = Lookup("elevenlabs-voice")?.Value ?? ElevenLabsClient.DefaultVoice;
            var client = new ElevenLabsClient(
                Http,
                eleven,
                Lookup("elevenlabs-stt-model")?.Value ?? ElevenLabsClient.DefaultTranscriptionModel,
                model,
                voice);
            return Cached(client, $"elevenlabs\n{model}\n{voice}");
        }

        var key = Lookup("openrouter-api-key")?.Value
            ?? throw new InvalidOperationException("No voice key. Run: snake-game set openrouter-api-key (or snake-game set elevenlabs-api-key)");
        var speechModel = Lookup("openrouter-tts-model")?.Value ?? OpenRouterAudioClient.DefaultSpeechModel;
        var openRouter = new OpenRouterAudioClient(
            Http,
            key,
            Lookup("openrouter-stt-model")?.Value ?? OpenRouterAudioClient.DefaultTranscriptionModel,
            speechModel);
        return Cached(openRouter, $"openrouter\n{speechModel}");
    }

    private ISpeechService Cached(ISpeechService speech, string variant) =>
        voiceCache == null ? speech : new CachedSpeechService(speech, voiceCache, variant, FixedLines);
}
