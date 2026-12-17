using System.Text.Json;
using System.Text.Json.Serialization;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>Something in the config file or in a command's value is wrong. The message is for the player.</summary>
internal sealed class ConfigException(string message) : Exception(message);

/// <summary>What <c>snake set</c> keeps in the config file: keys, models and the defaults for the game. Null means not set.</summary>
internal sealed record AppConfig
{
    public string? OpenRouterKey { get; init; }
    public string? Model { get; init; }
    public string? ElevenLabsKey { get; init; }
    public string? ElevenLabsSttModel { get; init; }
    public string? ElevenLabsTtsModel { get; init; }
    public string? ElevenLabsVoice { get; init; }
    public string? Microphone { get; init; }
    public bool? Sound { get; init; }

    public Speed? Speed { get; init; }
    public SnakeColor? Snake { get; init; }
    public BoardStyle? Board { get; init; }
    public int? Height { get; init; }
    public int? Width { get; init; }
    public int? Fruits { get; init; }
    public int? Obstacles { get; init; }

    /// <summary>The settings a game starts with: what was set, and the game's own defaults for the rest.</summary>
    internal GameSettings GameDefaults()
    {
        var defaults = new GameSettings();
        return new GameSettings
        {
            Speed = Speed ?? defaults.Speed,
            SnakeColor = Snake ?? defaults.SnakeColor,
            BoardColor = Board ?? defaults.BoardColor,
            BoardHeight = Height ?? defaults.BoardHeight,
            BoardWidth = Width ?? defaults.BoardWidth,
            FruitsNumber = Fruits ?? defaults.FruitsNumber,
            ObstaclesNumber = Obstacles ?? defaults.ObstaclesNumber,
        }.Normalize();
    }
}

/// <summary>Reads and writes the config file.</summary>
internal sealed class ConfigStore(string path)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    internal string Path { get; } = path;

    /// <summary>The config file's place: SNAKE_CONFIG, else the user's config folder (APPDATA on Windows, ~/.config elsewhere).</summary>
    internal static ConfigStore Default()
    {
        var custom = Environment.GetEnvironmentVariable("SNAKE_CONFIG");
        if (!string.IsNullOrWhiteSpace(custom))
        {
            return new ConfigStore(custom);
        }

        var folder = OperatingSystem.IsWindows()
            ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
            : Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } xdg
                ? xdg
                : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return new ConfigStore(System.IO.Path.Combine(folder, "snakegame", "config.json"));
    }

    /// <summary>An empty config when there is no file yet. A file that cannot be read is an error, so it is never overwritten by accident.</summary>
    internal AppConfig Load()
    {
        if (!File.Exists(Path))
        {
            return new AppConfig();
        }

        try
        {
            return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(Path), Json) ?? new AppConfig();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"Cannot read {Path}: {e.Message} Fix the file or delete it.");
        }
    }

    internal void Save(AppConfig config)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            // The file holds API keys: only its owner may read it
            var temporary = Path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(config, Json));
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            File.Move(temporary, Path, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"Cannot write {Path}: {e.Message}");
        }
    }
}
