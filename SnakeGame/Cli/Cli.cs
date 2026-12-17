using System.Reflection;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>The commands of the <c>snake</c> program: help, play, set, unset and config.</summary>
internal sealed class Cli(ConfigStore store, TextWriter output, TextWriter error, TextReader input, Func<string, string?>? environment = null)
{
    private static readonly IReadOnlySet<string> PlayFlags = new HashSet<string> { "ai", "voice", "no-sound", "help" };
    private static readonly IReadOnlySet<string> NoFlags = new HashSet<string> { "help" };

    private readonly Func<string, string?> environment = environment ?? Environment.GetEnvironmentVariable;

    /// <summary>Runs one command line and returns the exit code: 0 done, 1 failed, 2 the command line was wrong.</summary>
    internal async Task<int> RunAsync(string[] args)
    {
        try
        {
            var command = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
            var rest = args.Skip(1).ToArray();
            switch (command)
            {
                case "help" or "-h" or "--help":
                    return Help(rest.FirstOrDefault());
                case "version" or "--version" or "-v":
                    output.WriteLine($"snake {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}");
                    return 0;
                case "set":
                    return await SetAsync(Args.Parse(rest, NoFlags));
                case "unset":
                    return Unset(Args.Parse(rest, NoFlags));
                case "config":
                    return ShowConfig(Args.Parse(rest, NoFlags));
                case "play":
                    return await PlayAsync(Args.Parse(rest, PlayFlags));
                default:
                    throw new UsageException($"Unknown command '{args[0]}'. Run: snake help");
            }
        }
        catch (UsageException e)
        {
            error.WriteLine($"snake: {e.Message}");
            return 2;
        }
        catch (ConfigException e)
        {
            error.WriteLine($"snake: {e.Message}");
            return 1;
        }
    }

    // ---- help ----

    private int Help(string? topic)
    {
        switch (topic?.ToLowerInvariant())
        {
            case null:
                output.WriteLine(GeneralHelp);
                return 0;
            case "play":
                output.WriteLine(PlayHelp);
                return 0;
            case "set":
                output.WriteLine(SetHelp);
                return 0;
            case "unset":
                output.WriteLine("Usage: snake unset <name> [<name> ...]\n\nForgets a saved value, so the default (or the environment variable) applies again.\nRun 'snake help set' for the names.");
                return 0;
            case "config":
                output.WriteLine("Usage: snake config [path]\n\nShows every setting with its value and where the value comes from (config file, environment variable or default).\n'snake config path' prints only the place of the config file.");
                return 0;
            default:
                throw new UsageException($"No help for '{topic}'. Commands: play, set, unset, config");
        }
    }

    private const string GeneralHelp = """
        snake - Snake for the terminal, with AI and voice setup

        Usage:
          snake <command> [options]

        Commands:
          play     Play the game
          set      Save a key, a model or a game default
          unset    Forget a saved value
          config   Show every setting and the config file
          help     Show help: snake help <command>

        Getting started:
          snake set openrouter-key     Save your OpenRouter key (asked for, so it stays out of your shell history)
          snake play                   Play with your defaults
          snake play --ai              Describe the game you want in a chat
          snake play --voice           The same by talking (needs ffmpeg)
        """;

    private static string PlayHelp => $"""
        Usage: snake play [--ai | --voice] [options]

        Plays one game. Without --ai or --voice the game starts at once, with your saved defaults.

        Modes:
          --ai           Set the game up by chatting with the AI (needs: snake set openrouter-key)
          --voice        Set it up by talking (needs ffmpeg, and a key for OpenRouter or ElevenLabs)

        Options, for this game only (they beat what 'snake set' saved):
        {string.Join("\n", Setting.All.Where(s => s.IsGame).Select(s => $"  --{s.Name,-12} {s.Values,-20} {s.Description}"))}
          --no-sound     Turn the sound effects off

        In the game: arrow keys or WASD steer, Esc or Q quits.
        """;

    private static string SetHelp => $"""
        Usage: snake set <name> [value]
               snake set                 (this list)

        Saves a value in the config file. A key is asked for when you leave the value out,
        and is also read from the input: echo $KEY | snake set openrouter-key

        Names:
        {string.Join("\n", Setting.All.Select(s => $"  {s.Name,-22} {s.Values,-20} {s.Description}"))}

        An environment variable (OPENROUTER_API_KEY, OPENROUTER_MODEL, ELEVENLABS_API_KEY and so on)
        beats the config file. 'snake config' shows which one is used.
        """;

    // ---- set, unset, config ----

    private async Task<int> SetAsync(Args args)
    {
        if (args.Flags.Contains("help") || args.Positionals.Count == 0)
        {
            output.WriteLine(SetHelp);
            return 0;
        }
        if (args.Positionals.Count > 2 || args.Options.Count > 0)
        {
            throw new UsageException("Usage: snake set <name> [value]");
        }

        var setting = Setting.Find(args.Positionals[0])
            ?? throw new UsageException($"Unknown setting '{args.Positionals[0]}'. Run: snake set");
        var value = args.Positionals.Count == 2 ? args.Positionals[1] : null;
        if (value == null)
        {
            if (!setting.Secret)
            {
                throw new UsageException($"{setting.Name} needs a value: snake set {setting.Name} <{setting.Values}>");
            }
            value = await ReadSecretAsync(setting.Description);
        }

        AppConfig updated;
        try
        {
            updated = setting.Apply(store.Load(), value);
        }
        catch (ConfigException e) when (e.Message.StartsWith(setting.Name))
        {
            throw new UsageException(e.Message);
        }
        store.Save(updated);
        output.WriteLine($"{setting.Name} = {Show(setting, setting.Get(updated))}");
        output.WriteLine($"Saved in {store.Path}");
        if (new Services(updated, environment).Lookup(setting.Name) is { Source: "env" })
        {
            output.WriteLine($"Note: the environment variable {setting.EnvVar} is set and wins over the saved value.");
        }
        return 0;
    }

    private int Unset(Args args)
    {
        if (args.Flags.Contains("help") || args.Positionals.Count == 0 || args.Options.Count > 0)
        {
            throw new UsageException("Usage: snake unset <name> [<name> ...]");
        }

        var settings = args.Positionals
            .Select(name => Setting.Find(name) ?? throw new UsageException($"Unknown setting '{name}'. Run: snake set"))
            .ToList();
        var config = store.Load();
        foreach (var setting in settings)
        {
            config = setting.Apply(config, null);
        }
        store.Save(config);
        output.WriteLine($"Forgot {string.Join(", ", settings.Select(s => s.Name))}.");
        return 0;
    }

    private int ShowConfig(Args args)
    {
        if (args.Flags.Contains("help") || args.Options.Count > 0 || args.Positionals.Count > 1)
        {
            throw new UsageException("Usage: snake config [path]");
        }
        if (args.Positionals.Count == 1)
        {
            if (args.Positionals[0] != "path")
            {
                throw new UsageException("Usage: snake config [path]");
            }
            output.WriteLine(store.Path);
            return 0;
        }

        var config = store.Load();
        var services = new Services(config, environment);
        var defaults = new GameSettings();
        output.WriteLine($"Config file: {store.Path}{(File.Exists(store.Path) ? "" : " (not created yet)")}");
        output.WriteLine();
        output.WriteLine($"{"NAME",-22} {"VALUE",-24} SOURCE");
        foreach (var setting in Setting.All)
        {
            var found = services.Lookup(setting.Name);
            var fallback = setting.IsGame ? DefaultOf(setting, defaults) : null;
            var value = found?.Value ?? fallback;
            output.WriteLine($"{setting.Name,-22} {(value == null ? "-" : Show(setting, value)),-24} {found?.Source ?? (fallback != null ? "default" : "not set")}");
        }
        return 0;
    }

    private static string? DefaultOf(Setting setting, GameSettings defaults) => setting.Name switch
    {
        "speed" => defaults.Speed.ToString().ToLowerInvariant(),
        "snake" => defaults.SnakeColor.ToString().ToLowerInvariant(),
        "board" => defaults.BoardColor.ToString().ToLowerInvariant(),
        "height" => defaults.BoardHeight.ToString(),
        "width" => defaults.BoardWidth.ToString(),
        "fruits" => defaults.FruitsNumber.ToString(),
        "obstacles" => defaults.ObstaclesNumber.ToString(),
        _ => null,
    };

    /// <summary>A key shows only its last four characters.</summary>
    internal static string Show(Setting setting, string? value)
    {
        if (value == null)
        {
            return "-";
        }
        return setting.Secret ? (value.Length <= 8 ? "****" : "****" + value[^4..]) : value;
    }

    private async Task<string> ReadSecretAsync(string what)
    {
        if (Terminal.IsInteractive)
        {
            output.Write($"{what}\nValue (typing is hidden): ");
            var secret = new System.Text.StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter)
                {
                    break;
                }
                if (key.Key == ConsoleKey.Backspace)
                {
                    if (secret.Length > 0)
                    {
                        secret.Length--;
                    }
                }
                else if (!char.IsControl(key.KeyChar))
                {
                    secret.Append(key.KeyChar);
                }
            }
            output.WriteLine();
            return secret.ToString();
        }
        return await input.ReadLineAsync() ?? "";
    }

    // ---- play ----

    private async Task<int> PlayAsync(Args args)
    {
        if (args.Flags.Contains("help"))
        {
            output.WriteLine(PlayHelp);
            return 0;
        }
        if (args.Positionals.Count > 0)
        {
            throw new UsageException($"Unexpected '{args.Positionals[0]}'. Run: snake help play");
        }
        if (args.Flags.Contains("ai") && args.Flags.Contains("voice"))
        {
            throw new UsageException("Choose one: --ai or --voice.");
        }

        var config = store.Load();
        foreach (var (name, value) in args.Options)
        {
            var setting = Setting.Find(name) is { IsGame: true } found
                ? found
                : throw new UsageException($"Unknown option --{name}. Run: snake help play");
            try
            {
                config = setting.Apply(config, value);
            }
            catch (ConfigException e)
            {
                throw new UsageException(e.Message.Replace(setting.Name, "--" + setting.Name, StringComparison.Ordinal));
            }
        }
        Sounds.Enable(!args.Flags.Contains("no-sound") && config.Sound != false);

        if (!Terminal.IsInteractive)
        {
            error.WriteLine("snake: play needs a terminal: input and output must not be redirected.");
            return 1;
        }

        var defaults = config.GameDefaults();
        var services = new Services(config, environment);
        var settings = await ChooseSettingsAsync(args, services, defaults);
        if (settings == null)
        {
            return 0;
        }

        var (columns, rows) = ConsoleGame.RequiredSize(settings);
        if (Console.WindowWidth < columns || Console.WindowHeight < rows)
        {
            error.WriteLine($"snake: this game needs a terminal of at least {columns} x {rows}, and yours is {Console.WindowWidth} x {Console.WindowHeight}.");
            error.WriteLine("Make the window bigger, or use a smaller board: snake play --width 15 --height 15");
            return 1;
        }

        Terminal.Enter();
        try
        {
            Countdown();
            bool again;
            do
            {
                Terminal.Clear(Colors.BACKGROUND_GREEN);
                again = new ConsoleGame(settings).Play();
            }
            while (again);
        }
        finally
        {
            Terminal.Leave();
        }
        return 0;
    }

    /// <summary>The settings to play with: the defaults as they are, or what a chat with the AI settled. Null when the player left.</summary>
    private async Task<GameSettings?> ChooseSettingsAsync(Args args, Services services, GameSettings defaults)
    {
        var voiceMode = args.Flags.Contains("voice");
        if (!voiceMode && !args.Flags.Contains("ai"))
        {
            return defaults;
        }

        Terminal.EnableColors();
        if (voiceMode)
        {
            if (!services.HasVoiceKey)
            {
                throw new ConfigException("Voice needs a key. Run: snake set openrouter-key (or: snake set elevenlabs-key)");
            }

            using var voice = new Voice(services);
            var talk = new VoiceChat(new ChatSession(services.Chat), voice, defaults);
            switch (await talk.RunAsync())
            {
                case VoiceChat.Outcome.Play:
                    return talk.Settings;
                case VoiceChat.Outcome.Leave:
                    return null;
            }
            // The microphone failed: the same chat goes on by typing
        }

        if (!services.HasChatKey)
        {
            throw new ConfigException("AI setup needs an OpenRouter key. Run: snake set openrouter-key");
        }
        return await new TextChat(new ChatSession(services.Chat), defaults, input, output, color: true).RunAsync();
    }

    private static void Countdown()
    {
        const string Fact = "Nokia made Snake famous by preloading it on the Nokia 6110 in 1997.";
        Terminal.Clear(Colors.BACKGROUND_GREEN);
        Sounds.countdownSound.Play();
        for (var count = 3; count >= 1; count--)
        {
            var lines = AsciiArt.Render(count.ToString());
            var top = Math.Max(0, (Console.WindowHeight - lines.Length) / 2 - 1);
            for (var i = 0; i < lines.Length; i++)
            {
                Console.SetCursorPosition(Math.Max(0, (Console.WindowWidth - lines[i].Length) / 2), top + i);
                Console.Write(lines[i].Pastel(Colors.WHITE).PastelBg(Colors.BACKGROUND_GREEN));
            }
            var fact = Fact.Length < Console.WindowWidth ? Fact : "";
            Console.SetCursorPosition(Math.Max(0, (Console.WindowWidth - fact.Length) / 2), top + lines.Length + 2);
            Console.Write(fact.Pastel(Colors.MUTED).PastelBg(Colors.BACKGROUND_GREEN));
            Thread.Sleep(1000);
        }
        Sounds.countdownSound.Stop();
    }
}
