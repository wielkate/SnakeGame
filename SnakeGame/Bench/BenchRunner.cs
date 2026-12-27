using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// Two players play the same boards side by side: each is a local model, <see cref="BaselinePlayer"/> or the person
/// at the keyboard. Each game starts with the models loaded, one stopwatch times both, and a snake that fails waits
/// for the other. When neither player is the baseline, it plays each board unseen. Results are saved after every game.
/// </summary>
internal sealed class BenchRunner(HttpClient http, string url, string[] players, GameSettings settings, int games, TextWriter output)
{
    internal const int DefaultGames = 30;
    internal const string Me = "me";
    internal const string Baseline = "baseline";
    private const int Attempts = 3; // a game that the server failed is played again, on the same board
    private const int FrameMilliseconds = 30;
    private const int BetweenGamesMilliseconds = 3000;
    private static readonly TimeSpan MoveTimeout = TimeSpan.FromSeconds(10);

    private readonly string[] models = players.Where(IsModel).ToArray();
    private readonly List<BenchResult>[] results = { new(), new() };
    private readonly List<BenchResult> baseline = new();
    private readonly string started = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);

    /// <summary>The keys, needed when one of the players is <see cref="Me"/>.</summary>
    internal Keyboard Keyboard { get; } = new();

    internal static bool IsModel(string player) => player is not (Me or Baseline);

    /// <summary>The folder the results of each player go to, under the current folder.</summary>
    private string ResultPath(int side, string extension) => ResultPath(players[side], extension);

    private string ResultPath(string player, string extension) =>
        Path.Combine("benchmark", BenchReport.Folder(player), $"{started}.{extension}");

    /// <summary>Loads the models, or says why they cannot be used. Loading is never part of a game's time.</summary>
    internal async Task<string?> LoadAsync(CancellationToken cancellationToken = default)
    {
        foreach (var model in models)
        {
            try
            {
                if (await new LocalModelClient(http, url, model).ChooseAsync("Heading: down\nNext cell for each move:\n- down: food\n- left: wall",
                        new[] { Direction.Down, Direction.Left }, cancellationToken) == null)
                {
                    return $"{model} did not answer with a move. Try another model with --player1 or --player2.";
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or UriFormatException or InvalidOperationException
                && !cancellationToken.IsCancellationRequested)
            {
                return $"the local model cannot be used: {e.Message}\nIs Ollama running, and the model there? Run: ollama pull {model}";
            }
        }
        return models.Length == 2 && await UnloadedAsync(cancellationToken) is { } missing
            ? $"{missing} did not stay loaded next to the other model. Both must fit in memory: choose smaller ones with --player1 and --player2."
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
            var yardstick = players.Contains(Baseline) ? null : await PlayBaselineAsync(seed, cancellationToken);
            if (yardstick != null)
            {
                screen?.ShowBaseline(yardstick.Game.Score);
            }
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

            if (yardstick != null)
            {
                baseline.Add(BenchResult.Of(game, seed, yardstick));
            }
            if (screen == null && yardstick != null)
            {
                output.WriteLine($"Game {game,3}/{games}  {"baseline",-20} {yardstick.Game.Score,3} fruits");
            }
            for (var side = 0; side < 2; side++)
            {
                var result = BenchResult.Of(game, seed, snakes[side]);
                // Only a model is asked: how long the others took for a move says nothing
                results[side].Add(IsModel(players[side]) ? result : result with { P95Latency = TimeSpan.Zero });
                if (screen == null)
                {
                    var r = results[side][^1];
                    output.WriteLine($"Game {game,3}/{games}  {players[side],-20} {r.Fruits,3} fruits  {BenchScreen.Clock(r.Time)}  {BenchReport.Name(r.End)}");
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

    /// <summary>One game of both players. A server error stops the other snake too, as the game does not count.</summary>
    private async Task<BenchSnake[]> PlayAsync(int game, int seed, BenchScreen? screen, CancellationToken cancellationToken)
    {
        var gate = new object();
        var snakes = new BenchSnake[2];
        for (var side = 0; side < 2; side++)
        {
            var other = 1 - side;
            snakes[side] = new BenchSnake(NewGame(seed),
                Player(players[side], screen != null, () => snakes[other].End != null), MoveTimeout, gate);
        }
        var wins = (results[0].Zip(results[1]).Count(p => p.First.Fruits > p.Second.Fruits),
            results[0].Zip(results[1]).Count(p => p.First.Fruits < p.Second.Fruits));

        if (screen != null && players.Contains(Me))
        {
            // The person says when the game starts, for both
            Keyboard.Forget();
            screen.Hint = "an arrow starts";
            screen.Draw(game, games, TimeSpan.Zero, snakes, wins);
            await Keyboard.WaitForTurnAsync(cancellationToken);
            screen.Hint = null;
        }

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

    /// <summary>
    /// How a player answers. The person, and a baseline that is watched, move at the game's speed.
    /// Once the other snake is out the baseline stops waiting: it can go on for thousands of moves.
    /// </summary>
    private Func<Game, CancellationToken, Task<Direction?>> Player(string player, bool watched, Func<bool> alone)
    {
        var tick = Theme.Delay(settings.Speed);
        return player switch
        {
            Me => async (game, cancellationToken) =>
            {
                await Task.Delay(tick, cancellationToken);
                return Keyboard.NextTurn() ?? game.Direction;
            },
            Baseline => async (game, cancellationToken) =>
            {
                if (watched && !alone())
                {
                    await Task.Delay(tick, cancellationToken);
                }
                return BaselinePlayer.Choose(game);
            },
            _ => new AiPlayer(new LocalModelClient(http, url, player)).AskAsync,
        };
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
            File.WriteAllText(ResultPath(side, "csv"), BenchReport.Csv(board, players[1 - side], results[side]));
            File.WriteAllText(ResultPath(side, "md"), BenchReport.Summary(players[side], players[1 - side], results[side], results[1 - side], setup, baseline));
        }
        if (baseline.Count > 0)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ResultPath(Baseline, "csv"))!);
            File.WriteAllText(ResultPath(Baseline, "csv"), BenchReport.Csv(board, "-", baseline));
        }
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
