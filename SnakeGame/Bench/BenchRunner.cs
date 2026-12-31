using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// Two players (local models, or one model with two prompts) play the same boards side by side. Each game starts with both models loaded, one stopwatch
/// times both, and a snake that fails waits for the other. <see cref="BaselinePlayer"/> plays each board too. Results are saved after every game.
/// </summary>
internal sealed class BenchRunner(
    HttpClient http, string url, string[] models, Prompt[] prompts, GameSettings settings, int games, TextWriter output)
{
    internal const int DefaultGames = 30;
    private const int Attempts = 3; // a game that the server failed is played again, on the same board
    private const int FrameMilliseconds = 100;
    private const int BetweenGamesMilliseconds = 3000;
    private static readonly TimeSpan MoveTimeout = TimeSpan.FromSeconds(10);

    private readonly LocalModelClient[] clients = models.Select(m => new LocalModelClient(http, url, m)).ToArray();
    private readonly string[] names = models.Select((m, side) => PlayerName(m, prompts[side])).ToArray();
    private readonly List<BenchResult>[] results = { new(), new() };
    private readonly List<BenchResult> baseline = new();
    private readonly string started = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>What a side is called on screen and in the results: the model, and its prompt when not the plain one.</summary>
    internal static string PlayerName(string model, Prompt prompt) =>
        prompt == Prompt.Plain ? model : $"{model}+{prompt.ToString().ToLowerInvariant()}";

    /// <summary>The folder the results of each player go to, under the current folder.</summary>
    private string ResultPath(int side, string extension) => ResultPath(names[side], extension);

    private string ResultPath(string player, string extension) =>
        Path.Combine("benchmark", BenchReport.Folder(player), $"{started}.{extension}");

    /// <summary>Loads both models, or says why they cannot be used. Loading is never part of a game's time.</summary>
    internal async Task<string?> LoadAsync(CancellationToken cancellationToken = default)
    {
        for (var side = 0; side < 2; side++)
        {
            try
            {
                if (await clients[side].ChooseAsync("Heading: down\nNext cell for each move:\n- down: food\n- left: wall",
                        new[] { Direction.Down, Direction.Left }, cancellationToken) == null)
                {
                    return $"{models[side]} did not answer with a move. Try another model: --models <left>,<right>";
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or UriFormatException or InvalidOperationException
                && !cancellationToken.IsCancellationRequested)
            {
                return $"the local model cannot be used: {e.Message}\nIs Ollama running, and the model there? Run: ollama pull {models[side]}";
            }
        }
        return await UnloadedAsync(cancellationToken) is { } missing
            ? $"{missing} did not stay loaded next to the other model. Both must fit in memory: choose smaller ones with --models."
            : null;
    }

    /// <summary>A model that Ollama says is not in memory. Null when both are, or when the server cannot tell (LM Studio).</summary>
    private async Task<string?> UnloadedAsync(CancellationToken cancellationToken)
    {
        try
        {
            var root = url.TrimEnd('/');
            root = root.EndsWith("/v1", StringComparison.Ordinal) ? root[..^3] : root;
            using var answer = JsonDocument.Parse(await http.GetStringAsync($"{root}/api/ps", cancellationToken));
            var loaded = answer.RootElement.GetProperty("models").EnumerateArray()
                .Select(m => m.GetProperty("name").GetString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return models.FirstOrDefault(m => !loaded.Contains(m) && !loaded.Contains(m + ":latest"));
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Plays all the games and returns false when the server made it stop.</summary>
    /// <param name="screen">Draws the games, or null for headless: then one line per finished game is written.</param>
    internal async Task<bool> RunAsync(BenchScreen? screen, CancellationToken cancellationToken)
    {
        for (var game = 1; game <= games; game++)
        {
            var seed = Random.Shared.Next();
            var yardstick = await PlayBaselineAsync(seed, cancellationToken);
            screen?.ShowBaseline(yardstick.Game.Score);
            BenchSnake[] snakes;
            for (var attempt = 1; ; attempt++)
            {
                // A model that waited long for the other one may have been unloaded
                if (await LoadAsync(cancellationToken) is { } problem)
                {
                    output.WriteLine(problem);
                    return false;
                }
                snakes = await PlayAsync(game, seed, screen, cancellationToken);
                if (snakes.All(s => s.Error == null))
                {
                    break;
                }
                if (attempt == Attempts)
                {
                    output.WriteLine($"Game {game} failed {Attempts} times: {snakes.First(s => s.Error != null).Error}");
                    return false;
                }
            }

            baseline.Add(BenchResult.Of(game, seed, yardstick));
            if (screen == null)
            {
                output.WriteLine($"Game {game,3}/{games}  {"baseline",-20} {yardstick.Game.Score,3} fruits");
            }
            for (var side = 0; side < 2; side++)
            {
                results[side].Add(BenchResult.Of(game, seed, snakes[side]));
                if (screen == null)
                {
                    var r = results[side][^1];
                    output.WriteLine($"Game {game,3}/{games}  {names[side],-20} {r.Fruits,3} fruits  {BenchScreen.Clock(r.Time)}  {BenchReport.Name(r.End)}");
                }
            }
            Save();

            if (screen != null && game < games)
            {
                await Task.Delay(BetweenGamesMilliseconds, cancellationToken);
            }
        }
        return true;
    }

    /// <summary>The same settings and seed give every player the same obstacles and first fruits.</summary>
    // The walls take two rows, and one column of the grid.
    private Game NewGame(int seed) =>
        new(settings.BoardWidth - 1, settings.BoardHeight - 2, settings.FruitsNumber, settings.ObstaclesNumber, new Random(seed));

    /// <summary>The baseline's game. It needs no server and takes about a second at most.</summary>
    private async Task<BenchSnake> PlayBaselineAsync(int seed, CancellationToken cancellationToken)
    {
        var snake = new BenchSnake(NewGame(seed),
            (game, _) => Task.FromResult<Direction?>(BaselinePlayer.Choose(game)), MoveTimeout, new object());
        var stopwatch = Stopwatch.StartNew();
        await Task.Run(() => snake.RunAsync(() => stopwatch.Elapsed, cancellationToken), cancellationToken);
        return snake;
    }

    /// <summary>One game of both models. A server error stops the other snake too, as the game does not count.</summary>
    private async Task<BenchSnake[]> PlayAsync(int game, int seed, BenchScreen? screen, CancellationToken cancellationToken)
    {
        var gate = new object();
        var snakes = clients.Select((client, side) => new BenchSnake(
            NewGame(seed),
            new AiPlayer(client, prompts[side]).AskAsync, MoveTimeout, gate)).ToArray();
        var wins = (results[0].Zip(results[1]).Count(p => p.First.Fruits > p.Second.Fruits),
            results[0].Zip(results[1]).Count(p => p.First.Fruits < p.Second.Fruits));

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var stopwatch = Stopwatch.StartNew();
        var running = snakes.Select(snake => Task.Run(async () =>
        {
            await snake.RunAsync(() => stopwatch.Elapsed, stop.Token);
            if (snake.Error != null)
            {
                stop.Cancel();
            }
        })).ToArray();
        var both = Task.WhenAll(running);

        while (screen != null && !both.IsCompleted)
        {
            lock (gate)
            {
                screen.Draw(game, games, stopwatch.Elapsed, snakes, wins);
            }
            await Task.WhenAny(both, Task.Delay(FrameMilliseconds, cancellationToken));
        }

        try
        {
            await both;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
        }
        cancellationToken.ThrowIfCancellationRequested();

        if (screen != null && snakes.All(s => s.Error == null))
        {
            wins.Item1 += snakes[0].Game.Score > snakes[1].Game.Score ? 1 : 0;
            wins.Item2 += snakes[0].Game.Score < snakes[1].Game.Score ? 1 : 0;
            screen.Draw(game, games, snakes.Max(s => s.Time), snakes, wins);
        }
        return snakes;
    }

    private void Save()
    {
        var board = $"{settings.BoardWidth}x{settings.BoardHeight}";
        var setup = $"""
            - Started: {started}
            - Board {board}, {settings.FruitsNumber} fruits, {settings.ObstaclesNumber} obstacles
            - Server: {url}
            - Move time limit: {MoveTimeout.TotalSeconds:0} s
            - Machine: {RuntimeInformation.OSDescription}, {Environment.ProcessorCount} logical processors, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1L << 30)} GB memory
            """;
        for (var side = 0; side < 2; side++)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ResultPath(side, "csv"))!);
            File.WriteAllText(ResultPath(side, "csv"), BenchReport.Csv(board, names[1 - side], results[side]));
            File.WriteAllText(ResultPath(side, "md"), BenchReport.Summary(names[side], names[1 - side], results[side], results[1 - side], setup, baseline));
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ResultPath("baseline", "csv"))!);
        File.WriteAllText(ResultPath("baseline", "csv"), BenchReport.Csv(board, "-", baseline));
    }

    /// <summary>Where the results are, or nothing when no game was finished.</summary>
    internal void WriteSaved()
    {
        if (results[0].Count > 0)
        {
            output.WriteLine($"{results[0].Count} of {games} games saved: {ResultPath(0, "csv")} and {ResultPath(1, "csv")}");
        }
    }
}
