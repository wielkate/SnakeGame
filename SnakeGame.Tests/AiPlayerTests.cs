using System.Globalization;
using System.Net;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Tests;

public class AiPlayerTests
{
    private sealed class FakeModel(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return answer();
        }
    }

    private static HttpResponseMessage Says(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } })),
    };

    private static BenchSnake Snake(FakeModel model, Game game, TimeSpan? timeout = null) =>
        new(game, new AiPlayer(new LocalModelClient(new HttpClient(model))).AskAsync, timeout ?? TimeSpan.FromSeconds(5), new object());

    [Fact]
    public async Task The_model_gets_the_map()
    {
        var model = new FakeModel(() => Says("""{"move":"left"}"""));

        var move = await new AiPlayer(new LocalModelClient(new HttpClient(model))).AskAsync(new Game(3, 3, 0, 0, new Random(1)));

        Assert.Equal(Direction.Left, move);
        using var body = JsonDocument.Parse(model.Bodies.Single());
        var map = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Equal(
            "Heading: down\nHead: (x=0, y=1)\nFood: \nNext cell for each move:\n" +
            "- down to (x=0, y=2): empty\n- left to (x=-1, y=1): wall\n- right to (x=1, y=1): empty\n" +
            "Map (columns are x, rows are y):\n     0  1  2\n  0  T  .  .\n  1  H  .  .\n  2  .  .  .",
            map);
    }

    [Fact]
    public async Task The_reason_prompt_asks_for_a_reason_before_the_move()
    {
        var model = new FakeModel(() => Says("""{"reason":"Food is below.","move":"down"}"""));

        var move = await new AiPlayer(new LocalModelClient(new HttpClient(model)), Prompt.Reason).AskAsync(new Game(3, 3, 0, 0, new Random(1)));

        Assert.Equal(Direction.Down, move);
        using var body = JsonDocument.Parse(model.Bodies.Single());
        var schema = body.RootElement.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema");
        Assert.Equal(["reason", "move"], schema.GetProperty("properties").EnumerateObject().Select(p => p.Name));
        Assert.Equal(200, body.RootElement.GetProperty("max_tokens").GetInt32());
    }

    [Fact]
    public async Task The_history_prompt_tells_the_last_moves_and_the_moves_without_food()
    {
        var model = new FakeModel(() => Says("""{"move":"right"}"""));
        var player = new AiPlayer(new LocalModelClient(new HttpClient(model)), Prompt.History);
        var game = new Game(10, 10, 0, 0, new Random(1));

        await player.AskAsync(game);
        game.Tick(Direction.Right);
        await player.AskAsync(game);
        game.Tick(Direction.Down);
        await player.AskAsync(game);

        using var body = JsonDocument.Parse(model.Bodies.Last());
        var state = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.StartsWith("Your last moves, oldest first: right, down\nMoves since you last ate: 2 (the game ends at 100)\n", state);
    }

    [Theory]
    [InlineData("""{"move":"up"}""")]
    [InlineData("I would go right")]
    public async Task An_unusable_answer_sends_the_snake_straight_on_into_the_wall(string content)
    {
        var snake = Snake(new FakeModel(() => Says(content)), new Game(10, 10, 0, 0, new Random(1)));

        await snake.RunAsync(() => TimeSpan.Zero);

        // From (0, 1) heading down there are 8 cells, then the wall: no move turns it away
        Assert.Equal(EndReason.Wall, snake.End);
        Assert.Equal(9, snake.Moves);
        Assert.Equal(9, snake.Invalid);
    }

    [Fact]
    public async Task A_late_answer_counts_as_invalid()
    {
        var snake = new BenchSnake(new Game(10, 3, 0, 0, new Random(1)),
            async (_, token) => { await Task.Delay(Timeout.Infinite, token); return Direction.Right; },
            TimeSpan.FromMilliseconds(10), new object());

        await snake.RunAsync(() => TimeSpan.Zero);

        Assert.Equal(EndReason.Wall, snake.End);
        Assert.Equal(snake.Moves, snake.Invalid);
    }

    [Fact]
    public async Task A_snake_that_goes_in_circles_is_stopped()
    {
        var turns = new[] { Direction.Right, Direction.Down, Direction.Left, Direction.Up };
        var next = 0;
        var snake = new BenchSnake(new Game(6, 6, 0, 0, new Random(1)),
            (_, _) => Task.FromResult<Direction?>(turns[next++ % turns.Length]), TimeSpan.FromSeconds(5), new object());

        await snake.RunAsync(() => TimeSpan.Zero);

        Assert.Equal(EndReason.Stalled, snake.End);
        Assert.Equal(36, snake.Moves);
    }

    [Fact]
    public async Task Time_and_p95_latency_come_from_the_stopwatch()
    {
        var now = TimeSpan.Zero;
        var answers = 0;
        // Answer n takes n * 100 ms
        var snake = new BenchSnake(new Game(10, 30, 0, 0, new Random(1)),
            (_, _) => { now += TimeSpan.FromMilliseconds(100 * ++answers); return Task.FromResult<Direction?>(Direction.Down); },
            TimeSpan.FromSeconds(5), new object());

        await snake.RunAsync(() => now);

        Assert.Equal(29, snake.Moves);
        Assert.Equal(TimeSpan.FromMilliseconds(2800), snake.P95Latency); // 28th of 29
        Assert.Equal(TimeSpan.FromMilliseconds(100 * 29 * 30 / 2), snake.Time);
    }

    [Fact]
    public async Task A_server_error_ends_the_game()
    {
        var snake = Snake(new FakeModel(() => new HttpResponseMessage(HttpStatusCode.NotFound)), new Game(10, 10, 1, 0, new Random(1)));

        await snake.RunAsync(() => TimeSpan.Zero);

        Assert.Equal(EndReason.ServerError, snake.End);
        Assert.Contains("404", snake.Error);
    }

    [Fact]
    public async Task A_failed_board_is_covered_without_any_text()
    {
        var snake = new BenchSnake(new Game(24, 18, 0, 0, new Random(1)),
            (_, _) => Task.FromResult<Direction?>(Direction.Down), TimeSpan.FromSeconds(5), new object());
        await snake.RunAsync(() => TimeSpan.Zero);
        var screen = new BenchScreen(new GameSettings(), new[] { "a", "b" });

        var frame = string.Join("\n", screen.Frame(1, 1, TimeSpan.Zero, new[] { snake, snake }, (0, 0)));

        Assert.Contains("FAILED", frame);
        Assert.DoesNotContain("GAME OVER", frame); // drawn in pixels
        Assert.DoesNotContain("Hit the wall", frame);
    }

    [Fact]
    public async Task The_baseline_eats_many_fruits_without_crashing()
    {
        var snake = new BenchSnake(new Game(10, 10, 3, 3, new Random(1)),
            (game, _) => Task.FromResult<Direction?>(BaselinePlayer.Choose(game)), TimeSpan.FromSeconds(5), new object());

        await snake.RunAsync(() => TimeSpan.Zero);

        Assert.True(snake.End is EndReason.Stalled or EndReason.Won, $"ended: {snake.End}");
        Assert.True(snake.Game.Score > 50, $"fruits: {snake.Game.Score}");
    }

    [Fact]
    public void The_report_reads_the_same_in_every_locale()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("pl-PL");
            var result = new BenchResult(1, 7, 3, 40, TimeSpan.FromSeconds(12.5), TimeSpan.FromMilliseconds(900), 2, EndReason.Self);

            Assert.EndsWith("\n1,7,25x20,other,3,40,12.5,900,2,self\n", BenchReport.Csv("25x20", "other", new[] { result }));
            Assert.Contains("Fruits per game: 3.0", BenchReport.Summary("a", "b", new[] { result }, new[] { result }, "", new[] { result }));
            Assert.Equal("qwen3.5_4b", BenchReport.Folder("qwen3.5:4b"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
