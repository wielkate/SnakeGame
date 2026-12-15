using System.Globalization;
using System.Text;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Evals;

internal static class Program
{
    private const string Usage = """
        Scores how well models on OpenRouter turn plain-language descriptions into game settings.

          dotnet run --project evals -- [--models a,b] [--runs N]       (from the repository root)
          $env:OPENROUTER_API_KEY = "your-key"                          (PowerShell)

          --models a,b   OpenRouter model ids to compare, such as google/gemini-2.5-flash-lite.
                         Default: the list in models.json, which also holds the prices behind the cost column
          --runs N       times each case is asked per model. Default 1

        Every case is one request per run, and retries are off. Mind the rate limits yourself.
        One report per model is printed and saved in evals/results/<model>/.
        """;

    private static async Task<int> Main(string[] args)
    {
        string[]? models = null;
        var runs = 1;
        var i = 0;
        string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value.");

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
                        if (!int.TryParse(Next(), NumberStyles.None, CultureInfo.InvariantCulture, out runs) || runs < 1)
                        {
                            throw new ArgumentException("--runs needs a whole number of at least 1.");
                        }

                        break;
                    case "-h" or "--help":
                        Console.WriteLine(Usage);
                        return 0;
                    default:
                        throw new ArgumentException($"Cannot use '{args[i]}'. Try --help.");
                }
            }

            return await RunAsync(models, runs);
        }
        catch (Exception e) when (e is ArgumentException or InvalidDataException or IOException or JsonException)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
    }

    private static async Task<int> RunAsync(string[]? models, int runs)
    {
        Console.OutputEncoding = Encoding.UTF8;

        var cases = EvalDataset.Load(Path.Combine("evals", "cases.json"));
        var prices = LoadModels(Path.Combine("evals", "models.json"));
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

        Console.Error.WriteLine($"{cases.Count} cases x {runs} run(s) = {cases.Count * runs} requests per model, {models.Length} model(s).");

        var startedAt = DateTimeOffset.UtcNow;
        var modelRuns = new List<ModelRun>();
        foreach (var model in models)
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var client = new OpenRouterClient(http, key, model, attempts: 1);
            var run = await Runner.RunAsync(model, client, cases, runs, Console.Error, cancellation.Token);
            modelRuns.Add(run with { Price = prices.GetValueOrDefault(model) });

            if (cancellation.IsCancellationRequested)
            {
                break;
            }
        }

        var outDir = Path.Combine("evals", "results");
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

        return modelRuns.Any(r => r.StoppedBecause is not null) ? 1 : 0;
    }

    private static string FileName(string model) =>
        string.Concat(model.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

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
