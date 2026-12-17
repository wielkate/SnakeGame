using System.Text;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>Something in the config file or in a command's value is wrong. The message is for the player.</summary>
internal sealed class ConfigException(string message) : Exception(message);

/// <summary>What the config file keeps: game defaults, keys, models and a few other things. Null means not set.</summary>
internal sealed record AppConfig
{
    public string? OpenRouterKey { get; init; }
    public string? ElevenLabsKey { get; init; }

    public string? OpenRouterModel { get; init; }
    public string? OpenRouterSttModel { get; init; }
    public string? OpenRouterTtsModel { get; init; }
    public string? ElevenLabsSttModel { get; init; }
    public string? ElevenLabsTtsModel { get; init; }

    public string? ElevenLabsVoice { get; init; }
    public string? Microphone { get; init; }
    public bool? Sound { get; init; }

    public Speed? Speed { get; init; }
    public SnakeColor? SnakeColor { get; init; }
    public BoardStyle? Board { get; init; }
    public int? Height { get; init; }
    public int? Width { get; init; }
    public int? Fruits { get; init; }
    public int? Obstacles { get; init; }

    /// <summary>What a new config file starts with: the game's own defaults, sound on and a default for every model and the voice.</summary>
    internal static AppConfig Defaults()
    {
        var game = new GameSettings();
        return new AppConfig
        {
            Speed = game.Speed,
            SnakeColor = game.SnakeColor,
            Board = game.BoardColor,
            Height = game.BoardHeight,
            Width = game.BoardWidth,
            Fruits = game.FruitsNumber,
            Obstacles = game.ObstaclesNumber,
            OpenRouterModel = OpenRouterClient.DefaultModel,
            OpenRouterSttModel = OpenRouterAudioClient.DefaultTranscriptionModel,
            OpenRouterTtsModel = OpenRouterAudioClient.DefaultSpeechModel,
            ElevenLabsSttModel = ElevenLabsClient.DefaultTranscriptionModel,
            ElevenLabsTtsModel = ElevenLabsClient.DefaultSpeechModel,
            ElevenLabsVoice = ElevenLabsClient.DefaultVoice,
            Sound = true,
        };
    }

    /// <summary>The settings a game starts with: what was set, and the game's own defaults for the rest.</summary>
    internal GameSettings GameDefaults()
    {
        var defaults = new GameSettings();
        return new GameSettings
        {
            Speed = Speed ?? defaults.Speed,
            SnakeColor = SnakeColor ?? defaults.SnakeColor,
            BoardColor = Board ?? defaults.BoardColor,
            BoardHeight = Height ?? defaults.BoardHeight,
            BoardWidth = Width ?? defaults.BoardWidth,
            FruitsNumber = Fruits ?? defaults.FruitsNumber,
            ObstaclesNumber = Obstacles ?? defaults.ObstaclesNumber,
        }.Normalize();
    }
}

/// <summary>
/// Reads and writes the config file, a small TOML subset: <c>name = "text"</c>, <c>name = 5</c> or <c>name = true</c>,
/// with # comments. An empty value ("") means not set.
/// </summary>
internal sealed class ConfigStore(string path)
{
    internal string Path { get; } = path;

    /// <summary>Settings that earlier versions wrote and that are now one per provider (openrouter-stt-model and so on).</summary>
    private static readonly string[] Retired = { "stt-model", "tts-model" };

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
        return new ConfigStore(System.IO.Path.Combine(folder, "snakegame", "config.toml"));
    }

    /// <summary>
    /// The config as the file has it. With no file yet, the file is created with the defaults, so there is something to edit.
    /// A place that cannot be written is not an error here: the game then runs on its defaults.
    /// </summary>
    internal AppConfig LoadOrCreate()
    {
        if (File.Exists(Path))
        {
            return Load();
        }

        var defaults = AppConfig.Defaults();
        try
        {
            Save(defaults);
        }
        catch (ConfigException)
        {
        }
        return defaults;
    }

    /// <summary>The file's config, or the defaults a new file would have. Nothing is written.</summary>
    internal AppConfig LoadOrDefaults() => File.Exists(Path) ? Load() : AppConfig.Defaults();

    /// <summary>An empty config when there is no file. A file that cannot be read is an error, so it is never overwritten by accident.</summary>
    internal AppConfig Load()
    {
        if (!File.Exists(Path))
        {
            return new AppConfig();
        }

        string text;
        try
        {
            text = File.ReadAllText(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"Cannot read {Path}: {e.Message}");
        }

        var config = new AppConfig();
        var number = 0;
        foreach (var line in text.Split('\n'))
        {
            number++;
            if (!TryParseLine(line, out var name, out var value, out var problem))
            {
                if (problem != null)
                {
                    throw new ConfigException($"{Path} line {number}: {problem}");
                }
                continue;
            }

            if (Retired.Contains(name))
            {
                continue; // from an earlier version of the file: the line stays where it is, and nothing reads it
            }

            var setting = Setting.Find(name)
                ?? throw new ConfigException($"{Path} line {number}: unknown setting '{name}'. Run: snake-game set");
            try
            {
                config = setting.Apply(config, value);
            }
            catch (ConfigException e)
            {
                throw new ConfigException($"{Path} line {number}: {e.Message}");
            }
        }
        return config;
    }

    /// <summary>
    /// Writes every setting. A file that is already there keeps its comments, its order and its own lines:
    /// only the lines of the settings change, and a missing one is added at the end of its part.
    /// </summary>
    internal void Save(AppConfig config)
    {
        try
        {
            var text = File.Exists(Path) ? Update(File.ReadAllText(Path), config) : Template(config);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);
            // The file holds API keys: only its owner may read it
            var temporary = Path + ".tmp";
            File.WriteAllText(temporary, text);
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

    /// <summary>A whole config file: the four parts, each setting with a comment about it.</summary>
    internal static string Template(AppConfig config)
    {
        var text = new StringBuilder();
        foreach (var section in Sections.All)
        {
            if (text.Length > 0)
            {
                text.Append('\n');
            }
            text.Append("# ").Append(section).Append('\n');
            foreach (var setting in Setting.All.Where(s => s.Section == section))
            {
                text.Append("# ").Append(setting.Description).Append(" [").Append(setting.Values).Append("]\n");
                text.Append(Line(setting, config)).Append('\n');
            }
        }
        return text.ToString();
    }

    /// <summary>The text of a config file with the values of <paramref name="config"/> in it.</summary>
    internal static string Update(string existing, AppConfig config)
    {
        var lines = existing.Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
        foreach (var setting in Setting.All)
        {
            var replacement = Line(setting, config);
            var index = lines.FindIndex(line => TryParseLine(line, out var name, out _, out _) && name.Equals(setting.Name, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                lines[index] = replacement;
                continue;
            }

            // Not in the file yet: it goes after the last line of its part, or in a new part
            var header = lines.FindIndex(line => line.Trim().Equals("# " + setting.Section, StringComparison.OrdinalIgnoreCase));
            if (header < 0)
            {
                lines.Add("");
                lines.Add("# " + setting.Section);
                lines.Add(replacement);
                continue;
            }
            var end = header + 1;
            while (end < lines.Count && lines[end].Trim().Length > 0)
            {
                end++;
            }
            lines.Insert(end, replacement);
        }
        return string.Join('\n', lines) + "\n";
    }

    private static string Line(Setting setting, AppConfig config)
    {
        var value = setting.Get(config);
        var written = value == null ? "\"\""
            : setting.Kind is ValueKind.Number or ValueKind.Switch ? value
            : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        return $"{setting.Name} = {written}";
    }

    /// <summary>
    /// Reads one line. False with no problem for a blank or comment line, false with a problem for a line that is wrong.
    /// </summary>
    internal static bool TryParseLine(string line, out string name, out string value, out string? problem)
    {
        name = "";
        value = "";
        problem = null;
        var text = line.Trim();
        if (text.Length == 0 || text[0] == '#')
        {
            return false;
        }

        var equals = text.IndexOf('=');
        if (equals <= 0)
        {
            problem = $"expected name = value, found '{text}'.";
            return false;
        }

        name = text[..equals].Trim().ToLowerInvariant();
        var rest = text[(equals + 1)..].Trim();
        if (rest.StartsWith('"'))
        {
            var written = new StringBuilder();
            var i = 1;
            for (; i < rest.Length && rest[i] != '"'; i++)
            {
                if (rest[i] == '\\' && i + 1 < rest.Length)
                {
                    i++;
                }
                written.Append(rest[i]);
            }
            if (i >= rest.Length)
            {
                problem = $"the text of {name} has no closing quote.";
                return false;
            }
            var after = rest[(i + 1)..].Trim();
            if (after.Length > 0 && after[0] != '#')
            {
                problem = $"unexpected '{after}' after the value of {name}.";
                return false;
            }
            value = written.ToString();
            return true;
        }

        var hash = rest.IndexOf('#');
        value = (hash >= 0 ? rest[..hash] : rest).Trim();
        return true;
    }
}
