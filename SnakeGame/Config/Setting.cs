using SnakeGame.Core;

namespace SnakeGame;

/// <summary>One name that <c>snake set</c> understands, with how to read, check and store its value.</summary>
/// <param name="EnvVar">An environment variable that wins over the config file, or null.</param>
/// <param name="IsGame">Changes how a game looks or plays, so <c>snake play --name value</c> accepts it too.</param>
/// <param name="Apply">Returns the config with the value stored, or cleared when the value is null. Throws <see cref="ConfigException"/> for a bad value.</param>
internal sealed record Setting(
    string Name,
    string Description,
    string Values,
    bool Secret,
    string? EnvVar,
    bool IsGame,
    Func<AppConfig, string?> Get,
    Func<AppConfig, string?, AppConfig> Apply)
{
    internal static readonly IReadOnlyList<Setting> All = new[]
    {
        Text("openrouter-key", "OpenRouter API key, for AI setup (and for voice, unless ElevenLabs is used)", "OPENROUTER_API_KEY", secret: true,
            c => c.OpenRouterKey, (c, v) => c with { OpenRouterKey = v }),
        Text("model", $"OpenRouter model for AI setup (default {OpenRouterClient.DefaultModel})", "OPENROUTER_MODEL", secret: false,
            c => c.Model, (c, v) => c with { Model = v }),
        Text("elevenlabs-key", "ElevenLabs API key: voice then uses ElevenLabs instead of OpenRouter", "ELEVENLABS_API_KEY", secret: true,
            c => c.ElevenLabsKey, (c, v) => c with { ElevenLabsKey = v }),
        Text("elevenlabs-stt-model", $"ElevenLabs speech-to-text model (default {ElevenLabsClient.DefaultTranscriptionModel})", "ELEVENLABS_STT_MODEL", secret: false,
            c => c.ElevenLabsSttModel, (c, v) => c with { ElevenLabsSttModel = v }),
        Text("elevenlabs-tts-model", $"ElevenLabs text-to-speech model (default {ElevenLabsClient.DefaultSpeechModel})", "ELEVENLABS_TTS_MODEL", secret: false,
            c => c.ElevenLabsTtsModel, (c, v) => c with { ElevenLabsTtsModel = v }),
        Text("elevenlabs-voice", $"ElevenLabs voice id (default {ElevenLabsClient.DefaultVoice})", "ELEVENLABS_VOICE_ID", secret: false,
            c => c.ElevenLabsVoice, (c, v) => c with { ElevenLabsVoice = v }),
        Text("microphone", "Microphone for voice mode, as ffmpeg names it: a PulseAudio source (Linux), a device index (macOS) or a device name (Windows). Default: the system's",
            null, secret: false, c => c.Microphone, (c, v) => c with { Microphone = v }),
        Switch("sound", "Sound effects", c => c.Sound, (c, v) => c with { Sound = v }),

        Choice<Speed>("speed", "Game speed", c => c.Speed, (c, v) => c with { Speed = v }),
        Choice<SnakeColor>("snake", "Snake color", c => c.Snake, (c, v) => c with { Snake = v }),
        Choice<BoardStyle>("board", "Board style (the walls)", c => c.Board, (c, v) => c with { Board = v }),
        Number("height", "Board height", GameSettings.HeightRange, c => c.Height, (c, v) => c with { Height = v }),
        Number("width", "Board width", GameSettings.WidthRange, c => c.Width, (c, v) => c with { Width = v }),
        Number("fruits", "Fruits on the board", GameSettings.FruitsRange, c => c.Fruits, (c, v) => c with { Fruits = v }),
        Number("obstacles", "Obstacles on the board", GameSettings.ObstaclesRange, c => c.Obstacles, (c, v) => c with { Obstacles = v }),
    };

    internal static Setting? Find(string name) =>
        All.FirstOrDefault(setting => setting.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static Setting Text(string name, string description, string? env, bool secret,
        Func<AppConfig, string?> get, Func<AppConfig, string?, AppConfig> set) =>
        new(name, description, secret ? "<key>" : "<text>", secret, env, false, get, (config, value) =>
            value == null ? set(config, null)
            : string.IsNullOrWhiteSpace(value) ? throw new ConfigException($"{name} needs a value.")
            : set(config, value.Trim()));

    private static Setting Switch(string name, string description, Func<AppConfig, bool?> get, Func<AppConfig, bool?, AppConfig> set) =>
        new(name, description, "on|off", false, null, false, config => get(config) is { } on ? (on ? "on" : "off") : null, (config, value) =>
            value == null ? set(config, null)
            : value.Trim().ToLowerInvariant() switch
            {
                "on" or "true" or "yes" => set(config, true),
                "off" or "false" or "no" => set(config, false),
                _ => throw new ConfigException($"{name} must be on or off."),
            });

    private static Setting Choice<T>(string name, string description, Func<AppConfig, T?> get, Func<AppConfig, T?, AppConfig> set)
        where T : struct, Enum
    {
        var names = Enum.GetNames<T>().Select(n => n.ToLowerInvariant()).ToArray();
        return new(name, description, string.Join("|", names), false, null, true, config => get(config)?.ToString().ToLowerInvariant(), (config, value) =>
        {
            if (value == null)
            {
                return set(config, null);
            }
            return names.Contains(value.Trim().ToLowerInvariant()) && Enum.TryParse<T>(value.Trim(), ignoreCase: true, out var found)
                ? set(config, found)
                : throw new ConfigException($"{name} must be one of: {string.Join(", ", names)}.");
        });
    }

    private static Setting Number(string name, string description, Limits limits, Func<AppConfig, int?> get, Func<AppConfig, int?, AppConfig> set) =>
        new(name, description, $"{limits.Min}-{limits.Max}", false, null, true, config => get(config)?.ToString(), (config, value) =>
            value == null ? set(config, null)
            : int.TryParse(value, out var number) && number >= limits.Min && number <= limits.Max ? set(config, number)
            : throw new ConfigException($"{name} must be a number from {limits.Min} to {limits.Max}."));
}
