using SnakeGame.Core;

namespace SnakeGame.Tests;

public class GameTests
{
    // Always picks the first candidate, so fruit appears in the first free cell by column, then row
    private sealed class FirstChoice : Random
    {
        public override int Next(int maxValue) => 0;
    }

    private static Game NewGame(int width = 10, int height = 10, int fruits = 0, int obstacles = 0) =>
        new(width, height, fruits, obstacles, new FirstChoice());

    [Fact]
    public void Snake_starts_in_the_top_left_corner_moving_down()
    {
        var game = NewGame();

        Assert.Equal(new[] { new Position(0, 1), new Position(0, 0) }, game.Snake);
        Assert.Equal(Direction.Down, game.Direction);
    }

    [Fact]
    public void Moving_keeps_the_length_and_frees_the_tail()
    {
        var game = NewGame();

        Assert.Equal(TickResult.Moved, game.Tick(Direction.Down));

        Assert.Equal(new Position(0, 2), game.Head);
        Assert.Equal(2, game.Snake.Count);
        Assert.Equal(CellType.Free, game[new Position(0, 0)]);
    }

    [Fact]
    public void Turning_straight_back_is_ignored()
    {
        var game = NewGame();

        game.Tick(Direction.Up);

        Assert.Equal(new Position(0, 2), game.Head);
    }

    [Fact]
    public void Leaving_the_board_hits_the_wall()
    {
        var game = NewGame();

        Assert.Equal(TickResult.HitWall, game.Tick(Direction.Left));
        Assert.True(game.IsOver);
        Assert.Throws<InvalidOperationException>(() => game.Tick(Direction.Down));
    }

    [Fact]
    public void Eating_fruit_grows_the_snake_and_scores()
    {
        var game = NewGame(fruits: 1); // fruit at (0, 2)

        Assert.Equal(TickResult.AteFruit, game.Tick(Direction.Down));

        Assert.Equal(1, game.Score);
        Assert.Equal(3, game.Snake.Count);
        Assert.Single(game.Find(CellType.Fruit));
    }

    [Fact]
    public void Moving_into_the_cell_the_tail_leaves_is_allowed()
    {
        var game = NewGame(fruits: 2); // fruit at (0, 2) and (0, 3)
        game.Tick(Direction.Down);
        game.Tick(Direction.Down); // length 4, from (0, 3) up to (0, 0)
        game.Tick(Direction.Right);
        game.Tick(Direction.Up);

        // The snake now forms a square and chases its own tail
        var tail = game.Snake.Last();
        Assert.Equal(new Position(0, 2), tail);
        Assert.Equal(TickResult.Moved, game.Tick(Direction.Left));
        Assert.Equal(tail, game.Head);
    }

    [Fact]
    public void Running_into_the_body_ends_the_game()
    {
        var game = NewGame(fruits: 3); // fruit down the first column
        game.Tick(Direction.Down);
        game.Tick(Direction.Down);
        game.Tick(Direction.Down); // length 5
        game.Tick(Direction.Right);
        game.Tick(Direction.Up);

        Assert.Equal(TickResult.HitSelf, game.Tick(Direction.Left));
    }

    [Fact]
    public void Filling_the_board_wins_instead_of_looping_forever()
    {
        var game = NewGame(width: 3, height: 3, fruits: 9);
        Direction[] path =
        {
            Direction.Down, Direction.Right, Direction.Up, Direction.Up,
            Direction.Right, Direction.Down, Direction.Down,
        };

        var results = path.Select(game.Tick).ToList();

        Assert.Equal(TickResult.Won, results[^1]);
        Assert.Equal(9, game.Snake.Count);
    }

    [Fact]
    public void Hitting_an_obstacle_ends_the_game()
    {
        var game = NewGame(obstacles: 1); // obstacle at (1, 6)
        for (var i = 0; i < 5; i++)
        {
            game.Tick(Direction.Down); // to (0, 6)
        }

        Assert.Equal(TickResult.HitObstacle, game.Tick(Direction.Right));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Obstacles_never_touch_walls_or_each_other(int seed)
    {
        var game = new Game(14, 13, 5, 10, new Random(seed));
        var obstacles = game.Find(CellType.Obstacle).ToList();

        Assert.NotEmpty(obstacles);
        Assert.All(obstacles, o => Assert.True(o.X > 0 && o.Y > 0 && o.X < 13 && o.Y < 12));
        Assert.All(obstacles, o => Assert.DoesNotContain(obstacles, other =>
            other != o && Math.Abs(other.X - o.X) <= 1 && Math.Abs(other.Y - o.Y) <= 1));
    }
}
