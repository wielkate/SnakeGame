using System.Net;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Tests;

public class AiPlayerTests
{
    private sealed class FakeModel(Func<Task<HttpResponseMessage>> answer) : HttpMessageHandler
    {
        public List<string> Bodies { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            return await answer();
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
        var model = new FakeModel(() => Task.FromResult(Says("""{"move":"left"}""")));
        var player = Player(model);

        var move = await player.NextMoveAsync(new Game(3, 3, 0, 0, new Random(1)));

        Assert.Equal(Direction.Left, move);
        Assert.Equal(0, player.Fallbacks);
        using var body = JsonDocument.Parse(model.Bodies.Single());
        var map = body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Equal(
            "Heading: down\nHead: (x=0, y=1)\nFood: \nNext cell for each move:\n" +
            "- down to (x=0, y=2): empty\n- left to (x=-1, y=1): wall\n- right to (x=1, y=1): empty\n" +
            "Map (one character a cell; the top line is x modulo 10, each row starts with its y):\n   012\n 0 T..\n 1 H..\n 2 ...",
            map);
    }

    [Theory]
    [InlineData("""{"move":"up"}""")]
    [InlineData("I would go right")]
    public async Task An_unusable_answer_is_replaced_by_a_safe_move(string content)
    {
        var player = Player(new FakeModel(() => Task.FromResult(Says(content))));

        var move = await player.NextMoveAsync(new Game(10, 10, 1, 0, new Random(1)));

        Assert.Contains(move, new[] { Direction.Down, Direction.Right });
        Assert.Equal(1, player.Fallbacks);
    }

    [Fact]
    public async Task Without_waiting_the_snake_goes_straight_until_the_answer_arrives()
    {
        var answer = new TaskCompletionSource<HttpResponseMessage>();
        var model = new FakeModel(() => answer.Task);
        var player = Player(model);
        var game = new Game(10, 10, 0, 0, new Random(1));

        player.Ask(game);
        Assert.Equal(Direction.Down, player.Steer(game));
        player.Ask(game);
        Assert.Equal(Direction.Down, player.Steer(game));

        answer.SetResult(Says("""{"move":"right"}"""));
        await player.WaitForAnswerAsync();

        Assert.Equal(Direction.Right, player.Steer(game));
        Assert.Single(model.Bodies);
    }

    [Fact]
    public async Task A_server_error_is_replaced_by_a_safe_move()
    {
        var player = Player(new FakeModel(() => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound))));

        await player.NextMoveAsync(new Game(10, 10, 1, 0, new Random(1)));

        Assert.Equal(1, player.Fallbacks);
    }
}
