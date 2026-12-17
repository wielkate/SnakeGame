using SnakeGame.Core;

namespace SnakeGame;

/// <summary>How a value is written in the config file: text and choices in quotes, numbers and switches bare.</summary>
internal enum ValueKind { Text, Choice, Number, Switch }

/// <summary>The parts of the config file, in the order they appear. The title is the comment line above the part.</summary>
internal static class Sections
{
    internal const string Game = "global game settings";
    internal const string Keys = "API Keys";
    internal const string Models = "models";
    internal const string Other = "other";

    internal static readonly string[] All = { Game, Keys, Models, Other };
}

/// <summary>One name that the config file and <c>snake-game set</c> understand, with how to read, check and store its value.</summary>
/// <param name="EnvVar">An environment variable that wins over the config file, or null.</param>
/// <param name="IsGame">Changes how a game looks or plays, so <c>snake-game play --name value</c> accepts it too.</param>
/// <param name="Apply">Returns the config with the value stored, or cleared when the value is null. Throws <see cref="ConfigException"/> for a bad value.</param>
internal sealed record Setting(
    string Name,
    string Section,
    ValueKind Kind,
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
        Choice<Speed>("speed", "Game speed", c => c.Speed, (c, v) => c with { Speed = v }),
        Choice<SnakeColor>("snake-color", "Snake color", c => c.SnakeColor, (c, v) => c with { SnakeColor = v }),
        Choice<BoardStyle>("board", "Board style (the walls)", c => c.Board, (c, v) => c with { Board = v }),
        Number("height", "Board height", GameSettings.HeightRange, c => c.Height, (c, v) => c with { Height = v }),
        Number("width", "Board width", GameSettings.WidthRange, c => c.Width, (c, v) => c with { Width = v }),
        Number("fruits", "Fruits on the board", GameSettings.FruitsRange, c => c.Fruits, (c, v) => c with { Fruits = v }),
        Number("obstacles", "Obstacles on the board", GameSettings.ObstaclesRange, c => c.Obstacles, (c, v) => c with { Obstacles = v }),

        Text("openrouter-api-key", Sections.Keys, "OpenRouter API key, for AI setup (and for voice, unless ElevenLabs is used)", "OPENROUTER_API_KEY", secret: true,
            c => c.OpenRouterKey, (c, v) => c with { OpenRouterKey = v }),
        Text("elevenlabs-api-key", Sections.Keys, "ElevenLabs API key: voice then uses ElevenLabs instead of OpenRouter", "ELEVENLABS_API_KEY", secret: true,
            c => c.ElevenLabsKey, (c, v) => c with { ElevenLabsKey = v }),

        Text("openrouter-model", Sections.Models, $"OpenRouter model for the AI setup chat (default {OpenRouterClient.DefaultModel})", "OPENROUTER_MODEL", secret: false,
            c => c.OpenRouterModel, (c, v) => c with { OpenRouterModel = v }),
        Text("stt-model", Sections.Models,
            $"Speech-to-text model, of OpenRouter or ElevenLabs, whichever does the voice (empty: its default, {OpenRouterAudioClient.DefaultTranscriptionModel} / {ElevenLabsClient.DefaultTranscriptionModel})",
            "SNAKE_STT_MODEL", secret: false, c => c.SttModel, (c, v) => c with { SttModel = v }),
        Text("tts-model", Sections.Models,
            $"Text-to-speech model, of OpenRouter or ElevenLabs, whichever does the voice (empty: its default, {OpenRouterAudioClient.DefaultSpeechModel} / {ElevenLabsClient.DefaultSpeechModel})",
            "SNAKE_TTS_MODEL", secret: false, c => c.TtsModel, (c, v) => c with { TtsModel = v }),

        Switch("sound", "Sound effects", c => c.Sound, (c, v) => c with { Sound = v }),
        Text("elevenlabs-voice", Sections.Other, $"ElevenLabs voice id (default {ElevenLabsClient.DefaultVoice})", "ELEVENLABS_VOICE_ID", secret: false,
            c => c.ElevenLabsVoice, (c, v) => c with { ElevenLabsVoice = v }),
        Text("microphone", Sections.Other, "Microphone for voice mode, as ffmpeg names it: a PulseAudio source (Linux), a device index (macOS) or a device name (Windows). Empty: the system's",
            null, secret: false, c => c.Microphone, (c, v) => c with { Microphone = v }),
    };

    internal static Setting? Find(string name) =>
        All.FirstOrDefault(setting => setting.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static Setting Text(string name, string section, string description, string? env, bool secret,
        Func<AppConfig, string?> get, Func<AppConfig, string?, AppConfig> set) =>
        new(name, section, ValueKind.Text, description, secret ? "<key>" : "<text>", secret, env, false, get, (config, value) =>
            value == null ? set(config, null)
            : set(config, value.Trim().Length == 0 ? null : value.Trim()));

    private static Setting Switch(string name, string description, Func<AppConfig, bool?> get, Func<AppConfig, bool?, AppConfig> set) =>
        new(name, Sections.Other, ValueKind.Switch, description, "true|false", false, null, false, config => get(config) is { } on ? (on ? "true" : "false") : null, (config, value) =>
            string.IsNullOrWhiteSpace(value) ? set(config, null)
            : value.Trim().ToLowerInvariant() switch
            {
                "on" or "true" or "yes" => set(config, true),
                "off" or "false" or "no" => set(config, false),
                _ => throw new ConfigException($"{name} must be true or false."),
            });

    private static Setting Choice<T>(string name, string description, Func<AppConfig, T?> get, Func<AppConfig, T?, AppConfig> set)
        where T : struct, Enum
    {
        var names = Enum.GetNames<T>().Select(n => n.ToLowerInvariant()).ToArray();
        return new(name, Sections.Game, ValueKind.Choice, description, string.Join("|", names), false, null, true, config => get(config)?.ToString().ToLowerInvariant(), (config, value) =>
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return set(config, null);
            }
            return names.Contains(value.Trim().ToLowerInvariant()) && Enum.TryParse<T>(value.Trim(), ignoreCase: true, out var found)
                ? set(config, found)
                : throw new ConfigException($"{name} must be one of: {string.Join(", ", names)}.");
        });
    }

    private static Setting Number(string name, string description, Limits limits, Func<AppConfig, int?> get, Func<AppConfig, int?, AppConfig> set) =>
        new(name, Sections.Game, ValueKind.Number, description, $"{limits.Min}-{limits.Max}", false, null, true, config => get(config)?.ToString(), (config, value) =>
            string.IsNullOrWhiteSpace(value) ? set(config, null)
            : int.TryParse(value, out var number) && number >= limits.Min && number <= limits.Max ? set(config, number)
            : throw new ConfigException($"{name} must be a number from {limits.Min} to {limits.Max}."));
}
