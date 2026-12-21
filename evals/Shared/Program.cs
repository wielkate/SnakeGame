using System.Globalization;
using System.Text;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Evals;

internal static class Program
{
    private const string Usage = """
        Scores how well models on OpenRouter turn plain-language descriptions into game settings.

          dotnet run --project evals -- [--chat] [--models a,b] [--runs N] [--cases N] [--per-minute N]   (from the repository root)
          $env:OPENROUTER_API_KEY = "your-key"                               (PowerShell)

          --chat         play the scripted setup chats in chat-cases.json, as the game does, instead of
                         the one-shot descriptions in cases.json
          --models a,b   OpenRouter model ids to compare, such as google/gemini-2.5-flash-lite.
                         Default: the list in models.json, which also holds the prices behind the cost column
          --runs N       times each case is asked per model. Default 1
          --cases N      only the first N cases. Default: all
          --per-minute N after every N requests, wait 60 s before the next. Default: no waiting

        One-shot: every case is one request per run. With --chat every case is one whole chat per run, and
        every turn of it is a request, so the "requests" in the report are chats. Retries are off.
        Models are run one after another, and each case is repeated before the next one starts.
        One report per model is printed and saved in evals/results/call/<model>/ (evals/results/chat/<model>/ with --chat).
        With two or more models, a side-by-side comparison is also saved in evals/results/call/ (or chat/).
        """;

    private static async Task<int> Main(string[] args)
    {
        string[]? models = null;
        var runs = 1;
        var chat = false;
        int? caseLimit = null;
        int? perMinute = null;
        var i = 0;
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");

        int Positive()
        {
            var option = args[i];
            return int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= 1
                ? number
                : throw new ArgumentException($"{option} needs a whole number of at least 1.");
        }

        try
        {
            for (; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--models":
                        models = Next().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        break;
                    case "--runs":
                        runs = Positive();
                        break;
                    case "--cases":
                        caseLimit = Positive();
                        break;
                    case "--per-minute":
                        perMinute = Positive();
                        break;
                    case "--chat":
                        chat = true;
                        break;
                    case "-h" or "--help":
                        Console.WriteLine(Usage);
                        return 0;
                    default:
                        throw new ArgumentException($"Cannot use '{args[i]}'. Try --help.");
                }
            }

            return await RunAsync(models, runs, chat, caseLimit, perMinute);
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException or IOException or JsonException)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
    }

    private static async Task<int> RunAsync(string[]? models, int runs, bool chat, int? caseLimit, int? perMinute)
    {
        Console.OutputEncoding = Encoding.UTF8;

        // The chats and the one-shot descriptions go through the same stats and report, which only need a case's id and category
        var chats = chat ? ChatDataset.Load(Path.Combine("evals", "Chat", "chat-cases.json")).Take(caseLimit ?? int.MaxValue).ToList() : null;
        var cases = chats?.Select(c => c.ToEvalCase()).ToList()
            ?? EvalDataset.Load(Path.Combine("evals", "Call", "cases.json")).Take(caseLimit ?? int.MaxValue).ToList();
        var prices = LoadModels(Path.Combine("evals", "Shared", "models.json"));
        models ??= prices.Keys.ToArray();

        var key = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Set OPENROUTER_API_KEY to run the evals.");
        }

        using var cancellation = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
            Console.Error.WriteLine("Stopping after the request in flight. The report will cover what was asked so far.");
        };

        var requests = chats is null ? cases.Count * runs : chats.Sum(c => c.Turns.Length) * runs;
        Console.Error.WriteLine(chats is null
            ? $"{cases.Count} cases x {runs} run(s) = {requests} requests per model, {models.Length} model(s)."
            : $"{cases.Count} chats x {runs} run(s) = {requests} requests (one per turn) per model, {models.Length} model(s).");

        // One for the whole run: the limit belongs to the account, not to a model
        var pacer = perMinute is { } limit ? new Pacer(limit, Console.Error) : null;

        var startedAt = DateTimeOffset.UtcNow;
        var modelRuns = new List<ModelRun>();
        foreach (var model in models)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var client = new OpenRouterClient(http, key, model, attempts: 1);
            var run = chats is null
                ? await Runner.RunAsync(model, client, cases, runs, Console.Error, cancellation.Token, pacer)
                : await ChatRunner.RunAsync(model, client, chats, runs, Console.Error, cancellation.Token, pacer);
            modelRuns.Add(run with { Price = prices.GetValueOrDefault(model) });

            if (cancellation.IsCancellationRequested)
            {
                break;
            }
        }

        var outDir = chat ? Path.Combine("evals", "results", "chat") : Path.Combine("evals", "results", "call");
        var stamp = startedAt.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        foreach (var modelRun in modelRuns)
        {
            var markdown = Report.Markdown(startedAt, runs, [Stats.ForModel(modelRun, cases)]);
            Console.WriteLine(markdown);

            var modelDir = Path.Combine(outDir, FileName(modelRun.Model));
            Directory.CreateDirectory(modelDir);
            var stem = Path.Combine(modelDir, stamp);
            await File.WriteAllTextAsync(stem + ".md", markdown);
            await File.WriteAllTextAsync(stem + ".json", Report.Json(startedAt, runs, [modelRun]));
            Console.Error.WriteLine($"Saved {stem}.md and {stem}.json");
        }

        if (modelRuns.Count > 1)
        {
            var comparison = Report.Markdown(startedAt, runs, modelRuns.Select(r => Stats.ForModel(r, cases)).ToList());
            var path = Path.Combine(outDir, $"comparison-{stamp}.md");
            await File.WriteAllTextAsync(path, comparison);
            Console.Error.WriteLine($"Saved {path}");
        }

        return modelRuns.Any(r => r.StoppedBecause is not null) ? 1 : 0;
    }

    // ':' as in ":free" is allowed on Linux and macOS, but Windows could not check out a committed report
    private static string FileName(string model) =>
        string.Concat(model.Select(c => c == ':' || Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

    private sealed record ModelsFile(Dictionary<string, ModelEntry>? Models);

    // Anything else in an entry is for the reader and is ignored
    private sealed record ModelEntry(double? InputPricePerMillion, double? OutputPricePerMillion)
    {
        public TokenPrice? Price => InputPricePerMillion is { } input && OutputPricePerMillion is { } output ? new TokenPrice(input, output) : null;
    }

    /// <summary>The models in models.json with their prices, null for a model without both prices.</summary>
    internal static IReadOnlyDictionary<string, TokenPrice?> LoadModels(string path)
    {
        var models = JsonSerializer.Deserialize<ModelsFile>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })?.Models;
        return models is { Count: > 0 }
            ? models.ToDictionary(m => m.Key, m => m.Value.Price)
            : throw new InvalidDataException($"{path} lists no models.");
    }
}
