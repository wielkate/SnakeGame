namespace SnakeGame.Core;

/// <summary>
/// The turns the player pressed and the snake has not made yet. Keys come faster than the snake moves, so each
/// move takes one turn from the queue: a quick Right, Up, Left goes up one cell and then left, and no turn is lost.
/// A turn that repeats the last queued direction or goes straight back from it is dropped, and so is any turn
/// beyond the capacity, so mashing keys cannot build a long backlog of moves.
/// </summary>
public sealed class TurnQueue(Direction heading, int capacity = 3)
{
    private readonly Queue<Direction> turns = new();
    private Direction last = heading;

    /// <summary>Queues a turn, unless it changes nothing, goes straight back or the queue is full.</summary>
    public void Add(Direction turn)
    {
        if (turns.Count >= capacity || turn == last || Game.AreOpposite(last, turn))
        {
            return;
        }

        turns.Enqueue(turn);
        last = turn;
    }

    /// <summary>The direction for the next move: the oldest waiting turn, or the current one when none waits.</summary>
    public Direction Next(Direction current) => turns.Count > 0 ? turns.Dequeue() : current;
}
