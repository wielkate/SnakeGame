using System;
using System.Threading;
using Pastel;
using static SnakeGame.Colors;
using static SnakeGame.Enum;
using static SnakeGame.Parameters;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    // board[fromTop, fromLeft]
    // tuple(fromLeft, fromTop)
    // setCursorPosition(fromLeft, fromTop)
    internal class SnakeGame
    {
        internal static readonly PointType[,] board = new PointType[BOARD_HEIGHT, BOARD_WIDTH];

        private static readonly Random random = new Random();
        private static readonly Snake snake = new Snake();
        private static Direction currentDirection = Direction.Down;
        private static int score = 0;
        private static int scoreRow;

        internal static void Play(int row)
        {
            scoreRow = row;
            DrawBoard();
            snake.DrawSnake();
            DrawObstacles();
            DrawFruits();

            while (true)
            {
                currentDirection = ReadDirection(currentDirection);
                MoveSnake(currentDirection);
                snake.DrawSnake();
                Thread.Sleep(TIMEOUT);
            }
        }

        private static Direction ReadDirection(Direction currentDirection)
        {
            if (!Console.KeyAvailable)
            {
                return currentDirection;
            }

            var key = Console.ReadKey(true).Key;
            switch (key)
            {
                case ConsoleKey.LeftArrow when currentDirection != Direction.Right:
                    return Direction.Left;
                case ConsoleKey.RightArrow when currentDirection != Direction.Left:
                    return Direction.Right;
                case ConsoleKey.UpArrow when currentDirection != Direction.Down:
                    return Direction.Up;
                case ConsoleKey.DownArrow when currentDirection != Direction.Up:
                    return Direction.Down;
                default:
                    return currentDirection;
            };
        }

        private static void MoveSnake(Direction direction)
        {
            switch (direction)
            {
                case Direction.Left:
                    ChangePosition(-2, 0); // char size is 16 px wide (so +-2)
                    break;
                case Direction.Right:
                    ChangePosition(2, 0);
                    break;
                case Direction.Up:
                    ChangePosition(0, -1); // char size is 8 px hight (so +-1)
                    break;
                case Direction.Down:
                    ChangePosition(0, 1);
                    break;
            }
        }

        private static void ChangePosition(int changedLeft, int changedTop)
        {
            (int oldLeft, int oldTop) = snake.Head;
            (int newLeft, int newTop) = (oldLeft + changedLeft, oldTop + changedTop);

            if (newLeft < 0 || newTop < 0 || board[newTop, newLeft] == PointType.Wall)
            {
                ThrowAnException("Game is over. You just hit the wall");
            }
            else if (board[newTop, newLeft] == PointType.Snake)
            {
                ThrowAnException("Game is over. Don't eat youself!");
            }
            else if (board[newTop, newLeft] == PointType.Obstacle)
            {
                ThrowAnException("Game is over. You just hit an obstacle");
            }
            else if (board[newTop, newLeft] == PointType.Free)
            {
                snake.MoveTailToOldHead();
                snake.MoveHeadTo(newLeft, newTop);
            }
            else if (board[newTop, newLeft] == PointType.Fruit)
            {
                pickSound.Play();
                snake.Grow();
                snake.MoveHeadTo(newLeft, newTop);
                DrawFruit();
                Console.SetCursorPosition(BOARD_WIDTH + 1, scoreRow);
                Console.Write($"Your score is {++score}".Pastel(BLUE));
            }
            else
            {
                ThrowAnException($"Error in ChangePosition() method for arguments {newLeft}, {newTop}");
            }
        }
        private static void DrawObstacles()
        {
            var placed = 0;
            for (var attempt = 0; attempt < 1000 && placed < OBSTACLES_NUMBER; attempt++)
            {
                var fromLeft = (random.Next(1, (BOARD_WIDTH / 2) - 2) * 2) + 1; // odd nums, not next to a wall
                var fromTop = random.Next(2, BOARD_HEIGHT - 2);
                var nearStart = fromLeft <= 7 && fromTop <= 6;

                if (nearStart || HasObstacleNearby(fromLeft, fromTop))
                {
                    continue;
                }

                board[fromTop, fromLeft] = PointType.Obstacle;
                Console.SetCursorPosition(fromLeft, fromTop);
                Console.Write(OBSTACLE.PastelBg(DARK_BROWN));
                placed++;
            }
        }

        // Obstacles never touch each other or the walls, so every free cell stays reachable
        private static bool HasObstacleNearby(int fromLeft, int fromTop)
        {
            for (var top = fromTop - 1; top <= fromTop + 1; top++)
            {
                for (var left = fromLeft - 2; left <= fromLeft + 2; left += 2)
                {
                    if (board[top, left] == PointType.Obstacle)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static void DrawFruits()
        {
            for (var i = 0; i < FRUITS_NUMBER; i++)
            {
                DrawFruit();
            }
        }

        private static void DrawFruit()
        {
            var randomIndex = random.Next(FRUITS.Length);
            var randomFruit = FRUITS[randomIndex];

            int fromLeft;
            int fromTop;
            do
            {
                fromLeft = (random.Next(BOARD_WIDTH / 2) * 2) + 1; // odd nums
                fromTop = random.Next(BOARD_HEIGHT);
            }
            while (board[fromTop, fromLeft] != PointType.Free);

            board[fromTop, fromLeft] = PointType.Fruit;
            Console.SetCursorPosition(fromLeft, fromTop);
            Console.Write(randomFruit.PastelBg(DARK_BROWN));
        }

        private static void DrawBoard()
        {
            for (var fromTop = 0; fromTop < BOARD_HEIGHT; fromTop++)
            {
                for (var fromLeft = 0; fromLeft < BOARD_WIDTH; fromLeft++)
                {
                    if (fromTop == 0 || fromLeft == 0 || fromTop == BOARD_HEIGHT - 1 || fromLeft == BOARD_WIDTH - 1)
                    {
                        board[fromTop, fromLeft] = PointType.Wall;
                        Console.SetCursorPosition(fromLeft, fromTop);
                        Console.Write(BOARD.PastelBg(DARK_BROWN));
                    }
                    else
                    {
                        board[fromTop, fromLeft] = PointType.Free;
                        Console.Write(" ".PastelBg(DARK_BROWN));
                    }
                }
            }
        }

        private static void ThrowAnException(string message)
        {
            pickSound.Stop();
            gameOverSound.PlaySync();
            Console.SetCursorPosition(0, Math.Max(scoreRow + 1, BOARD_HEIGHT + 1));
            throw new Exception(message.Pastel(RED));
        }
    }
}