using SnakeGame.Evals;

namespace SnakeGame.Tests;

public class PacerTests
{
    [Fact]
    public async Task WaitsAMinuteAfterEveryFullBatch()
    {
        var waits = new List<int>();
        var request = 0;
        var pacer = new Pacer(20, TextWriter.Null, (pause, _) =>
        {
            Assert.Equal(TimeSpan.FromSeconds(60), pause);
            waits.Add(request);
            return Task.CompletedTask;
        });

        for (request = 1; request <= 45; request++)
        {
            await pacer.WaitAsync(CancellationToken.None);
        }

        Assert.Equal([21, 41], waits);
    }
}
