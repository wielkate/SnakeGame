using SnakeGame.Core;

namespace SnakeGame.Tests;

public class TurnQueueTests
{
    private static Direction[] Moves(TurnQueue queue, Direction start, int count)
    {
        var moves = new Direction[count];
        var current = start;
        for (var i = 0; i < count; i++)
        {
            moves[i] = current = queue.Next(current);
        }

        return moves;
    }

    [Fact]
    public void Quick_turns_are_made_one_per_move()
    {
        var queue = new TurnQueue(Direction.Right);
        queue.Add(Direction.Up);
        queue.Add(Direction.Left);

        Assert.Equal(new[] { Direction.Up, Direction.Left, Direction.Left }, Moves(queue, Direction.Right, 3));
    }

    [Fact]
    public void Without_a_turn_the_snake_keeps_its_direction()
    {
        var queue = new TurnQueue(Direction.Right);

        Assert.Equal(new[] { Direction.Right, Direction.Right }, Moves(queue, Direction.Right, 2));
    }

    [Fact]
    public void A_turn_straight_back_is_dropped()
    {
        var queue = new TurnQueue(Direction.Right);
        queue.Add(Direction.Left);

        Assert.Equal(new[] { Direction.Right, Direction.Right }, Moves(queue, Direction.Right, 2));
    }

    [Fact]
    public void A_turn_straight_back_from_the_last_queued_turn_is_dropped()
    {
        var queue = new TurnQueue(Direction.Right);
        queue.Add(Direction.Up);
        queue.Add(Direction.Down);

        Assert.Equal(new[] { Direction.Up, Direction.Up }, Moves(queue, Direction.Right, 2));
    }

    [Fact]
    public void A_repeated_direction_takes_no_move()
    {
        var queue = new TurnQueue(Direction.Right);
        queue.Add(Direction.Right);
        queue.Add(Direction.Up);
        queue.Add(Direction.Up);

        Assert.Equal(new[] { Direction.Up, Direction.Up }, Moves(queue, Direction.Right, 2));
    }

    [Fact]
    public void Turns_beyond_the_capacity_are_dropped()
    {
        var queue = new TurnQueue(Direction.Right);
        queue.Add(Direction.Up);
        queue.Add(Direction.Left);
        queue.Add(Direction.Down);
        queue.Add(Direction.Right);

        Assert.Equal(new[] { Direction.Up, Direction.Left, Direction.Down, Direction.Down }, Moves(queue, Direction.Right, 4));
    }

    [Fact]
    public void A_turn_is_possible_again_once_the_queue_has_room()
    {
        var queue = new TurnQueue(Direction.Right, capacity: 1);
        queue.Add(Direction.Up);
        queue.Add(Direction.Left);
        Assert.Equal(Direction.Up, queue.Next(Direction.Right));

        queue.Add(Direction.Left);

        Assert.Equal(Direction.Left, queue.Next(Direction.Up));
    }
}
