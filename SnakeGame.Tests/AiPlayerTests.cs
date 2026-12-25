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

    private static AiPlayer Player(FakeModel model) =>
        new(new LocalModelClient(new HttpClient(model)), TimeSpan.FromSeconds(5));

    [Fact]
    public void Moves_that_crash_are_not_safe_moves()
    {
        var game = new Game(10, 10, 0, 0, new Random(1));

        // In the left column, heading down: the wall is left and the body is behind
        Assert.Equal(new[] { Direction.Down, Direction.Right }, MoveOptions.For(game).Select(o => o.Direction));
    }

    [Fact]
    public async Task The_model_gets_the_map_and_its_choice_is_made_even_into_a_wall()
    {
        var model = new FakeModel(() => Says("""{"move":"left"}"""));
        var player = Player(model);

        var move = await player.NextMoveAsync(new Game(3, 3, 0, 0, new Random(1)));

        Assert.Equal(Direction.Left, move);
        Assert.Equal(0, player.Fallbacks);
        using var body = JsonDocument.Parse(model.Bodies.Single());
        var map = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Equal(
            "Heading: down\nHead: (x=0, y=1)\nFood: \nNext cell for each move:\n" +
            "- down to (x=0, y=2): empty\n- left to (x=-1, y=1): wall\n- right to (x=1, y=1): empty\n" +
            "Map (columns are x, rows are y):\n     0  1  2\n  0  T  .  .\n  1  H  .  .\n  2  .  .  .",
            map);
    }

    [Theory]
    [InlineData("""{"move":"up"}""")]
    [InlineData("I would go right")]
    public async Task An_unusable_answer_is_replaced_by_a_safe_move(string content)
    {
        var player = Player(new FakeModel(() => Says(content)));

        var move = await player.NextMoveAsync(new Game(10, 10, 1, 0, new Random(1)));

        Assert.Contains(move, new[] { Direction.Down, Direction.Right });
        Assert.Equal(1, player.Fallbacks);
    }

    [Fact]
    public async Task A_server_error_is_replaced_by_a_safe_move()
    {
        var player = Player(new FakeModel(() => new HttpResponseMessage(HttpStatusCode.NotFound)));

        await player.NextMoveAsync(new Game(10, 10, 1, 0, new Random(1)));

        Assert.Equal(1, player.Fallbacks);
    }
}
