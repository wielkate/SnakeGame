using System.Collections.Concurrent;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// The only reader of the keys during a benchmark: Q and Esc quit, the arrows steer the player called "me".
/// The snake makes one turn per move, so quick presses are not lost.
/// </summary>
internal sealed class Keyboard
{
    private readonly ConcurrentQueue<Direction> turns = new();

    internal Direction? NextTurn() => turns.TryDequeue(out var turn) ? turn : null;

    internal void Forget() => turns.Clear();

    /// <summary>Waits for the first arrow, which stays queued as the first turn.</summary>
    internal async Task WaitForTurnAsync(CancellationToken cancellationToken)
    {
        while (turns.IsEmpty)
        {
            await Task.Delay(20, cancellationToken);
        }
    }

    /// <summary>Reads until the benchmark is cancelled, and cancels it on Q or Esc.</summary>
    internal async Task WatchAsync(CancellationTokenSource quit)
    {
        while (!quit.IsCancellationRequested)
        {
            while (Console.KeyAvailable)
            {
                var key = Console.ReadKey(true).Key;
                if (key is ConsoleKey.Q or ConsoleKey.Escape)
                {
                    quit.Cancel();
                }
                Direction? turn = key switch
                {
                    ConsoleKey.LeftArrow => Direction.Left,
                    ConsoleKey.RightArrow => Direction.Right,
                    ConsoleKey.UpArrow => Direction.Up,
                    ConsoleKey.DownArrow => Direction.Down,
                    _ => null,
                };
                if (turn is { } direction)
                {
                    turns.Enqueue(direction);
                }
            }
            await Task.Delay(20);
        }
    }
}
