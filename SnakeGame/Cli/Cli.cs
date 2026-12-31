using System.Reflection;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>The commands of the <c>snake-game</c> program: help, play, set and config.</summary>
internal sealed class Cli(ConfigStore store, TextWriter output, TextWriter error, TextReader input, Func<string, string?>? environment = null)
{
    private static readonly IReadOnlySet<string> PlayFlags = new HashSet<string> { "manual", "ai-typing", "ai-voice", "bench", "headless", "help" };
    private static readonly IReadOnlySet<string> NoFlags = new HashSet<string> { "help" };

    /// <summary>The order Esc goes round the setups, as in the menu.</summary>
    private static readonly SetupMode[] Modes = { SetupMode.Manual, SetupMode.AiText, SetupMode.AiVoice };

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
                    output.WriteLine($"snake-game {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}");
                    return 0;
                case "set":
                    return await SetAsync(Args.Parse(rest, NoFlags));
                case "config":
                    return ShowConfig(Args.Parse(rest, NoFlags));
                case "play":
                    return await PlayAsync(Args.Parse(rest, PlayFlags));
                default:
                    throw new UsageException($"Unknown command '{args[0]}'. Run: snake-game help");
            }
        }
        catch (UsageException e)
        {
            error.WriteLine($"snake-game: {e.Message}");
            return 2;
        }
        catch (ConfigException e)
        {
            error.WriteLine($"snake-game: {e.Message}");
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
            case "config":
                output.WriteLine("Usage: snake-game config [path]\n\nShows every setting with its value and where the value comes from (config file, environment variable or default).\n'snake-game config path' prints only the place of the config file.");
                return 0;
            default:
                throw new UsageException($"No help for '{topic}'. Commands: play, set, config");
        }
    }

    private const string GeneralHelp = """
        snake-game - Snake for the terminal, with AI and voice setup

        Usage:
          snake-game <command> [options]

        Commands:
          play     Play the game
          set      Save a setting in the config file
          config   Show every setting and the config file
          help     Show help: snake-game help <command>

        Getting started:
          snake-game set openrouter-api-key   Save your OpenRouter key (asked for, so it stays out of your shell history)
          snake-game play                     The menu: choose how to set the game up
          snake-game play --ai-typing         Describe the game you want in a chat
          snake-game play --ai-voice          The same by talking (ffmpeg too, on macOS and Linux)
          snake-game play --manual            Set it up by hand
          snake-game play --bench             Two models on your computer play against each other

        Your defaults (snake color, board, fruits, obstacles ...), keys and models are in the config file.
        Edit it, or use 'snake-game set'. 'snake-game config path' says where it is.
        """;

    private static string PlayHelp => $"""
        Usage: snake-game play [--manual | --ai-typing | --ai-voice] [options]
               snake-game play --bench [--manual] [--models <left>,<right>] [--prompts <left>,<right>]
                               [--games <n>] [--headless] [options]

        Plays one game. Without a mode or options the menu opens, and you choose how to set the game up there.
        With options and no mode the game starts at once: the options replace those settings, and the rest come from your defaults.

        Modes:
          --manual       Set the game up by hand, on a screen with a preview
          --ai-typing    Set it up by chatting with the AI (needs: snake-game set openrouter-api-key)
          --ai-voice     Set it up by talking (needs an OpenRouter key, and ffmpeg on macOS and Linux; ElevenLabs is used for the voice when its key is set)

        Benchmark:
          --bench        Two local models play side by side (Ollama or LM Studio; see local-ai-url,
                         local-ai-model and local-ai-model-2). Results go to benchmark/<model>/.
                         A path-finding baseline plays the same boards, into benchmark/baseline/.
          --models a,b   The two models, for this run only
          --prompts a,b  A prompt for each side: plain (default), reason or history. Without --models,
                         local-ai-model plays on both sides
          --manual       Set the board up by hand first (speed and snake color do not change how fast models play)
          --games n      How many games (default {BenchRunner.DefaultGames})
          --headless     Do not draw the boards: one line per finished game

        Options, for this game only (they beat the config file):
        {string.Join("\n", Setting.All.Where(s => s.IsGame).Select(s => $"  --{s.Name,-14} {s.Values,-20} {s.Description}"))}

        In the game: the arrow keys steer.
        In the setups, Esc goes on to the next one. Ctrl+C quits.
        """;

    private static string SetHelp => $"""
        Usage: snake-game set <name> [value]
               snake-game set                 (this list)

        Saves a value in the config file, which you can also edit by hand. A key is asked for when you
        leave the value out, and is also read from the input: echo $KEY | snake-game set openrouter-api-key

        Names:
        {string.Join("\n", Setting.All.Select(s => $"  {s.Name,-20} {s.Values,-20} {s.Description}"))}

        An environment variable (OPENROUTER_API_KEY, OPENROUTER_MODEL, ELEVENLABS_API_KEY and so on)
        beats the config file. 'snake-game config' shows which one is used.
        """;

    // ---- set, config ----

    private async Task<int> SetAsync(Args args)
    {
        if (args.Flags.Contains("help") || args.Positionals.Count == 0)
        {
            output.WriteLine(SetHelp);
            return 0;
        }
        if (args.Positionals.Count > 2 || args.Options.Count > 0)
        {
            throw new UsageException("Usage: snake-game set <name> [value]");
        }

        var setting = Setting.Find(args.Positionals[0])
            ?? throw new UsageException($"Unknown setting '{args.Positionals[0]}'. Run: snake-game set");
        var value = args.Positionals.Count == 2 ? args.Positionals[1] : null;
        if (value == null)
        {
            if (!setting.Secret)
            {
                throw new UsageException($"{setting.Name} needs a value: snake-game set {setting.Name} <{setting.Values}>");
            }
            value = await ReadSecretAsync(setting.Description);
        }

        AppConfig updated;
        try
        {
            updated = setting.Apply(store.LoadOrDefaults(), value);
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

    private int ShowConfig(Args args)
    {
        if (args.Flags.Contains("help") || args.Options.Count > 0 || args.Positionals.Count > 1)
        {
            throw new UsageException("Usage: snake-game config [path]");
        }
        if (args.Positionals.Count == 1)
        {
            if (args.Positionals[0] != "path")
            {
                throw new UsageException("Usage: snake-game config [path]");
            }
            output.WriteLine(store.Path);
            return 0;
        }

        var config = store.Load();
        var services = new Services(config, environment);
        var defaults = new GameSettings();
        output.WriteLine($"Config file: {store.Path}{(File.Exists(store.Path) ? "" : " (not created yet: 'snake-game play' or 'snake-game set' creates it)")}");
        output.WriteLine();
        output.WriteLine($"{"NAME",-22} {"VALUE",-24} SOURCE");
        foreach (var setting in Setting.All)
        {
            var found = services.Lookup(setting.Name);
            var fallback = DefaultOf(setting, defaults);
            var value = found?.Value ?? fallback;
            output.WriteLine($"{setting.Name,-22} {(value == null ? "-" : Show(setting, value)),-24} {found?.Source ?? (fallback != null ? "default" : "not set")}");
        }
        return 0;
    }

    private static string? DefaultOf(Setting setting, GameSettings defaults) => setting.Name switch
    {
        "speed" => defaults.Speed.ToString().ToLowerInvariant(),
        "snake-color" => defaults.SnakeColor.ToString().ToLowerInvariant(),
        "board" => defaults.BoardColor.ToString().ToLowerInvariant(),
        "height" => defaults.BoardHeight.ToString(),
        "width" => defaults.BoardWidth.ToString(),
        "fruits" => defaults.FruitsNumber.ToString(),
        "obstacles" => defaults.ObstaclesNumber.ToString(),
        "openrouter-model" => OpenRouterClient.DefaultModel,
        "openrouter-stt-model" => OpenRouterAudioClient.DefaultTranscriptionModel,
        "openrouter-tts-model" => OpenRouterAudioClient.DefaultSpeechModel,
        "elevenlabs-stt-model" => ElevenLabsClient.DefaultTranscriptionModel,
        "elevenlabs-tts-model" => ElevenLabsClient.DefaultSpeechModel,
        "elevenlabs-voice" => ElevenLabsClient.DefaultVoice,
        "local-ai-url" => LocalModelClient.DefaultUrl,
        "local-ai-model" => LocalModelClient.DefaultModel,
        "local-ai-model-2" => LocalModelClient.DefaultSecondModel,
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
            throw new UsageException($"Unexpected '{args.Positionals[0]}'. Run: snake-game help play");
        }
        var chosen = ModeFlags.Where(flag => args.Flags.Contains(flag.Name)).Select(flag => flag.Mode).ToList();
        if (chosen.Count > 1)
        {
            throw new UsageException("Choose one: --manual, --ai-typing or --ai-voice.");
        }

        var bench = args.Flags.Contains("bench");
        var benchOnly = args.Options.Keys.Where(k => k is "models" or "prompts" or "games").Concat(args.Flags.Where(f => f == "headless")).FirstOrDefault();
        if (!bench && benchOnly != null)
        {
            throw new UsageException($"--{benchOnly} goes with --bench.");
        }
        if (bench && chosen.Any(mode => mode != SetupMode.Manual))
        {
            throw new UsageException("--bench goes with --manual only: the AI setups are for a game you play.");
        }

        var config = store.LoadOrCreate();
        foreach (var (name, value) in args.Options.Where(o => o.Key is not ("models" or "prompts" or "games")))
        {
            var setting = Setting.Find(name) is { IsGame: true } found
                ? found
                : throw new UsageException($"Unknown option --{name}. Run: snake-game help play");
            try
            {
                config = setting.Apply(config, value);
            }
            catch (ConfigException e)
            {
                throw new UsageException(e.Message.Replace(setting.Name, "--" + setting.Name, StringComparison.Ordinal));
            }
        }

        if (bench)
        {
            return await BenchAsync(args, config.GameDefaults(), new Services(config, environment), manual: chosen.Count > 0);
        }

        if (!Terminal.IsInteractive)
        {
            error.WriteLine("snake-game: play needs a terminal: input and output must not be redirected.");
            return 1;
        }

        // Game options without a mode flag mean "play now": no menu, no setup, no loading screen
        var direct = chosen.Count == 0 && args.Options.Count > 0;
        var defaults = config.GameDefaults();
        var services = new Services(config, environment);
        var (columns, rows) = ConsoleGame.RequiredSize(defaults);
        if (Console.WindowWidth < columns || Console.WindowHeight < rows)
        {
            error.WriteLine($"snake-game: this game needs a terminal of at least {columns} x {rows}, and yours is {Console.WindowWidth} x {Console.WindowHeight}.");
            error.WriteLine("Make the window bigger, or use a smaller board: snake-game play --width 15 --height 15");
            return 1;
        }

        Terminal.Enter();
        try
        {
            var settings = direct ? defaults : await SetUpAsync(chosen.Count == 1 ? chosen[0] : null, services, defaults);
            var (gameColumns, gameRows) = ConsoleGame.RequiredSize(settings);
            if (Console.WindowWidth < gameColumns || Console.WindowHeight < gameRows)
            {
                Terminal.Leave();
                error.WriteLine($"snake-game: this board needs a terminal of at least {gameColumns} x {gameRows}, and yours is {Console.WindowWidth} x {Console.WindowHeight}.");
                return 1;
            }

            if (!direct)
            {
                LoadingScreen.Show(settings);
            }
            bool again;
            do
            {
                Terminal.Clear(Colors.BACKGROUND_GREEN);
                var (duelColumns, duelRows) = DuelScreen.RequiredSize(settings);
                again = new ConsoleGame(settings, Console.WindowWidth >= duelColumns && Console.WindowHeight >= duelRows).Play();
            }
            while (again);
        }
        finally
        {
            Terminal.Leave();
        }
        return 0;
    }

    // Names only: Enum.TryParse would also take numbers
    private static bool TryPrompt(string name, out Prompt prompt) =>
        Enum.TryParse(name, ignoreCase: true, out prompt) && name.All(char.IsLetter);

    private async Task<int> BenchAsync(Args args, GameSettings settings, Services services, bool manual)
    {
        var prompts = new[] { Prompt.Plain, Prompt.Plain };
        var withPrompts = args.Options.TryGetValue("prompts", out var names);
        if (withPrompts)
        {
            var parts = names!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 2 || !TryPrompt(parts[0], out prompts[0]) || !TryPrompt(parts[1], out prompts[1]))
            {
                throw new UsageException("--prompts takes two of plain, reason and history: --prompts <left>,<right>");
            }
        }
        var first = services.Lookup("local-ai-model")?.Value ?? LocalModelClient.DefaultModel;
        var models = args.Options.TryGetValue("models", out var list)
            ? list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : new[]
            {
                first,
                withPrompts ? first : services.Lookup("local-ai-model-2")?.Value ?? LocalModelClient.DefaultSecondModel,
            };
        var players = models.Length == 2 ? models.Select((m, side) => BenchRunner.PlayerName(m, prompts[side])).ToArray() : models;
        if (players.Length != 2 || BenchReport.Folder(players[0]).Equals(BenchReport.Folder(players[1]), StringComparison.OrdinalIgnoreCase))
        {
            throw new UsageException("The benchmark needs two different models or prompts: --models <left>,<right> or --prompts <left>,<right>");
        }
        var games = BenchRunner.DefaultGames;
        if (args.Options.TryGetValue("games", out var count) && (!int.TryParse(count, out games) || games < 1))
        {
            throw new UsageException("--games must be a number, 1 or more.");
        }

        var headless = args.Flags.Contains("headless");
        if (manual)
        {
            if (!Terminal.IsInteractive)
            {
                error.WriteLine("snake-game: --manual needs a terminal: input and output must not be redirected.");
                return 1;
            }

            GameSettings? chosen;
            Terminal.Enter();
            try
            {
                chosen = ManualSetupScreen.Show(settings, escape: "quit", enter: "start");
            }
            finally
            {
                Terminal.Leave();
            }
            if (chosen == null)
            {
                return 0;
            }
            settings = chosen;
        }
        if (!headless)
        {
            if (!Terminal.IsInteractive)
            {
                error.WriteLine("snake-game: the boards need a terminal. Add --headless to run without them.");
                return 1;
            }
            var (columns, rows) = BenchScreen.RequiredSize(settings);
            if (Console.WindowWidth < columns || Console.WindowHeight < rows)
            {
                error.WriteLine($"snake-game: the benchmark needs a terminal of at least {columns} x {rows}, and yours is {Console.WindowWidth} x {Console.WindowHeight}.");
                error.WriteLine("Make the window bigger, use a smaller board (--width 15 --height 15), or add --headless.");
                return 1;
            }
        }

        var url = services.Lookup("local-ai-url")?.Value ?? LocalModelClient.DefaultUrl;
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) }; // the first answer waits for the model to load
        using var quit = new CancellationTokenSource();
        var messages = new StringWriter(); // written after the game screen is gone
        var runner = new BenchRunner(http, url, models, prompts, settings, games, headless ? output : messages);

        output.WriteLine($"Loading {models[0]} and {models[1]} from {url} ...");
        if (await runner.LoadAsync() is { } problem)
        {
            error.WriteLine($"snake-game: {problem}");
            return 1;
        }

        var done = false;
        if (headless)
        {
            done = await runner.RunAsync(null, quit.Token);
        }
        else
        {
            Terminal.Enter();
            var keys = WatchQuitKeysAsync(quit);
            try
            {
                Terminal.Clear(Colors.BACKGROUND_GREEN);
                done = await runner.RunAsync(new BenchScreen(settings, players), quit.Token);
                if (done)
                {
                    // The last boards stay until the player has seen them
                    await Task.Delay(Timeout.Infinite, quit.Token);
                }
            }
            catch (OperationCanceledException) when (quit.IsCancellationRequested)
            {
            }
            finally
            {
                quit.Cancel();
                await keys;
                Terminal.Leave();
            }
        }

        output.Write(messages.ToString());
        runner.WriteSaved();
        return done || quit.IsCancellationRequested ? 0 : 1;
    }

    /// <summary>Cancels on Q or Esc.</summary>
    private static async Task WatchQuitKeysAsync(CancellationTokenSource quit)
    {
        while (!quit.IsCancellationRequested)
        {
            while (Console.KeyAvailable)
            {
                if (Console.ReadKey(true).Key is ConsoleKey.Q or ConsoleKey.Escape)
                {
                    quit.Cancel();
                }
            }
            await Task.Delay(50);
        }
    }

    private static readonly (string Name, SetupMode Mode)[] ModeFlags =
    {
        ("manual", SetupMode.Manual),
        ("ai-typing", SetupMode.AiText),
        ("ai-voice", SetupMode.AiVoice),
    };

    /// <summary>
    /// The settings to play with. With no mode the menu comes first, once.
    /// Esc goes round the setups (manual, typing, voice), and each one starts afresh. A mode flag only picks the first one.
    /// </summary>
    private static async Task<GameSettings> SetUpAsync(SetupMode? flag, Services services, GameSettings defaults)
    {
        var mode = flag ?? Menu.Choose(services);
        var asked = true; // the first mode was asked for, so a missing key is an error; going round, a mode without a key is skipped
        while (true)
        {
            if (Missing(mode, services) is { } problem)
            {
                if (asked)
                {
                    throw new ConfigException(problem);
                }
                mode = Next(mode);
                continue;
            }
            asked = false;
            var settings = mode switch
            {
                SetupMode.Manual => ManualSetupScreen.Show(defaults),
                SetupMode.AiText => await ChatAsync(services, defaults, voiceMode: false),
                _ => await ChatAsync(services, defaults, voiceMode: true),
            };
            if (settings != null)
            {
                return settings;
            }
            mode = Next(mode);
            Sounds.pickSound.Play();
        }
    }

    private static SetupMode Next(SetupMode mode) => Modes[(Array.IndexOf(Modes, mode) + 1) % Modes.Length];

    /// <summary>A chat that starts afresh and is gone when the player leaves it.</summary>
    private static async Task<GameSettings?> ChatAsync(Services services, GameSettings defaults, bool voiceMode)
    {
        using var chat = new ChatbotTab(services, defaults);
        return await chat.Run(voiceMode);
    }

    /// <summary>What is missing to use the setup, or null when it can be used.</summary>
    private static string? Missing(SetupMode mode, Services services)
    {
        if (mode == SetupMode.Manual)
        {
            return null;
        }
        if (!services.HasChatKey)
        {
            return "AI setup needs an OpenRouter key. Run: snake-game set openrouter-api-key";
        }
        return mode == SetupMode.AiVoice && !services.HasVoiceKey
            ? "Voice needs a key. Run: snake-game set openrouter-api-key (or: snake-game set elevenlabs-api-key)"
            : null;
    }
}
