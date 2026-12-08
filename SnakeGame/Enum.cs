namespace SnakeGame
{
    internal class Enum
    {
        internal enum Direction
        {
            Up,
            Down,
            Left,
            Right
        }

        internal enum PointType
        {
            Free,
            Wall,
            Fruit,
            Snake,
            Obstacle
        }

        internal enum Row
        {
            BoardHeight,
            BoardWidth,
            FruitNumber,
            Obstacles,
            Speed,
            Board,
            Snake,
            Info,
            Chat,
            Message
        }

        internal enum SetupMode
        {
            AI,
            Manual
        }
    }
}
