using System.Diagnostics;

namespace SnakeGame.Evals;

/// <summary>Keeps a run under a per-minute request limit: after every <c>requests</c> calls it waits before sending the next.</summary>
internal sealed class Pacer(int requests, TextWriter log, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    internal static readonly TimeSpan Pause = TimeSpan.FromSeconds(60);

    private int sent;

    /// <summary>Call before every request. Returns how long it waited, so that the wait can be left out of the latency.</summary>
    public async Task<TimeSpan> WaitAsync(CancellationToken cancellationToken)
    {
        if (sent < requests)
        {
            sent++;
            return TimeSpan.Zero;
        }

        log.WriteLine($"{requests} requests sent, waiting {Pause.TotalSeconds:F0} s...");
        var started = Stopwatch.GetTimestamp();
        await (delay ?? Task.Delay)(Pause, cancellationToken);
        sent = 1;
        return Stopwatch.GetElapsedTime(started);
    }
}
