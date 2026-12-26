namespace SnakeGame.Core;

public enum EndReason { Wall, Self, Obstacle, Stalled, Won, ServerError }

/// <summary>
/// One model's snake in one benchmark game. It moves as fast as the model answers, and nothing helps it:
/// with no usable answer in time the snake goes straight on.
/// </summary>
/// <param name="ask">The model: a direction, or null when its answer is unusable.</param>
/// <param name="gate">Held while the game or the numbers change, so a screen can read them safely.</param>
public sealed class BenchSnake(Game game, Func<Game, CancellationToken, Task<Direction?>> ask, TimeSpan timeout, object gate)
{
    private readonly List<TimeSpan> latencies = new();

    public Game Game { get; } = game;
    public int Moves { get; private set; }

    /// <summary>Answers that were unusable or came too late.</summary>
    public int Invalid { get; private set; }

    /// <summary>Null while the snake plays.</summary>
    public EndReason? End { get; private set; }

    /// <summary>The stopwatch reading when the game ended.</summary>
    public TimeSpan Time { get; private set; }

    public string? Error { get; private set; }

    /// <summary>Moves without a fruit after which the game ends: as many as the board has cells.</summary>
    public int StallLimit => Game.Width * Game.Height;

    /// <summary>The latency that 95% of the answers did not exceed (nearest rank).</summary>
    public TimeSpan P95Latency =>
        latencies.Count == 0 ? TimeSpan.Zero : latencies.Order().ElementAt((latencies.Count * 95 + 99) / 100 - 1);

    /// <summary>Plays until the game ends.</summary>
    /// <param name="clock">The stopwatch that both snakes of a game share.</param>
    public async Task RunAsync(Func<TimeSpan> clock, CancellationToken cancellationToken = default)
    {
        var hungry = 0;
        while (End == null)
        {
            var asked = clock();
            Direction? answer = null;
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                limit.CancelAfter(timeout);
                try
                {
                    answer = await ask(Game, limit.Token);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                }
                catch (HttpRequestException e)
                {
                    lock (gate)
                    {
                        Error = e.Message;
                        Finish(EndReason.ServerError, clock());
                    }
                    return;
                }
            }
            cancellationToken.ThrowIfCancellationRequested();

            lock (gate)
            {
                var now = clock();
                latencies.Add(now - asked);
                if (answer == null)
                {
                    Invalid++;
                }

                var result = Game.Tick(answer ?? Game.Direction);
                Moves++;
                hungry = result == TickResult.AteFruit ? 0 : hungry + 1;
                EndReason? end = result switch
                {
                    TickResult.HitWall => EndReason.Wall,
                    TickResult.HitSelf => EndReason.Self,
                    TickResult.HitObstacle => EndReason.Obstacle,
                    TickResult.Won => EndReason.Won,
                    _ => hungry >= StallLimit ? EndReason.Stalled : null,
                };
                if (end is { } reason)
                {
                    Finish(reason, now);
                }
            }
        }
    }

    private void Finish(EndReason reason, TimeSpan now)
    {
        Time = now;
        End = reason;
    }
}
