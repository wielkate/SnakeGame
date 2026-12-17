using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// Finds keys and models for the AI and voice features. An environment variable wins over the config file,
/// so a shell can override what <c>snake set</c> saved.
/// </summary>
internal sealed class Services(AppConfig config, Func<string, string?>? environment = null)
{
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

    internal string Model => Lookup("model")?.Value ?? OpenRouterClient.DefaultModel;

    internal bool HasChatKey => Lookup("openrouter-key") != null;

    internal bool HasVoiceKey => Lookup("elevenlabs-key") != null || HasChatKey;

    /// <summary>Asks the model for the next answer of the setup chat.</summary>
    internal Task<ChatReply> Chat(IReadOnlyList<ChatTurn> history, SettingsDraft settled, CancellationToken cancellationToken)
    {
        var key = Lookup("openrouter-key")?.Value
            ?? throw new InvalidOperationException("No OpenRouter key. Run: snake set openrouter-key");
        return new OpenRouterClient(Http, key, Model).ChatAsync(history, settled, cancellationToken);
    }

    /// <summary>ElevenLabs when its key is set, otherwise OpenRouter.</summary>
    internal ISpeechService Speech()
    {
        if (Lookup("elevenlabs-key")?.Value is { } eleven)
        {
            return new ElevenLabsClient(
                Http,
                eleven,
                Lookup("elevenlabs-stt-model")?.Value ?? ElevenLabsClient.DefaultTranscriptionModel,
                Lookup("elevenlabs-tts-model")?.Value ?? ElevenLabsClient.DefaultSpeechModel,
                Lookup("elevenlabs-voice")?.Value ?? ElevenLabsClient.DefaultVoice);
        }

        var key = Lookup("openrouter-key")?.Value
            ?? throw new InvalidOperationException("No voice key. Run: snake set openrouter-key (or snake set elevenlabs-key)");
        return new OpenRouterAudioClient(Http, key);
    }
}
