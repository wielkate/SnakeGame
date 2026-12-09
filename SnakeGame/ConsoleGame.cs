using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Pastel;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    /// <summary>Draws a <see cref="Game"/> and feeds it the arrow keys.</summary>
    internal class ConsoleGame
    {
        private readonly GameSettings settings;
        private readonly Random random = new Random();
        private readonly Game game;
        private readonly int scoreRow;
        private readonly HashSet<Position> drawnFruits = new HashSet<Position>();

        internal ConsoleGame(GameSettings settings, int scoreRow)
        {
            this.settings = settings;
            this.scoreRow = scoreRow;
            // The walls take two rows, and one column of the double-width grid
            game = new Game(settings.BoardWidth - 1, settings.BoardHeight - 2,
                settings.FruitsNumber, settings.ObstaclesNumber, random);
        }

        private int ScoreColumn => (settings.BoardWidth * 2) + 1;

        internal void Play()
        {
            Console.CursorVisible = false;
            DrawBoard();
            var direction = game.Direction;

            while (!game.IsOver)
            {
                direction = ReadDirection(direction);
                var tail = game.Snake.Last();
                var oldHead = game.Head;
                var result = game.Tick(direction);

                if (result == TickResult.HitWall || result == TickResult.HitSelf || result == TickResult.HitObstacle)
                {
                    End(result);
                    return;
                }

                if (game[tail] == CellType.Free)
                {
                    Draw(tail, "  ");
                }
                Draw(oldHead, Theme.Body(settings.SnakeColor));
                Draw(game.Head, Theme.Head(settings.SnakeColor));

                if (result == TickResult.AteFruit || result == TickResult.Won)
                {
                    pickSound.Play();
                    DrawNewFruit();
                    Console.SetCursorPosition(ScoreColumn, scoreRow);
                    Console.Write($"Your score is {game.Score}".Pastel(BLUE));
                }

                if (result == TickResult.Won)
                {
                    End(result);
                    return;
                }

                Thread.Sleep(Theme.Delay(settings.Speed));
            }
        }

        private static Direction ReadDirection(Direction current)
        {
            if (!Console.KeyAvailable)
            {
                return current;
            }

            return Console.ReadKey(true).Key switch
            {
                ConsoleKey.LeftArrow => Direction.Left,
                ConsoleKey.RightArrow => Direction.Right,
                ConsoleKey.UpArrow => Direction.Up,
                ConsoleKey.DownArrow => Direction.Down,
                _ => current,
            };
        }

        private void DrawBoard()
        {
            var width = settings.BoardWidth * 2;
            var wall = Theme.Board(settings.BoardColor);

            for (var top = 0; top < settings.BoardHeight; top++)
            {
                for (var left = 0; left < width; left++)
                {
                    var isWall = top == 0 || left == 0 || top == settings.BoardHeight - 1 || left == width - 1;
                    Console.SetCursorPosition(left, top);
                    Console.Write((isWall ? wall : " ").PastelBg(DARK_BROWN));
                }
            }

            foreach (var part in game.Snake)
            {
                Draw(part, Theme.Body(settings.SnakeColor));
            }
            Draw(game.Head, Theme.Head(settings.SnakeColor));

            foreach (var obstacle in game.Find(CellType.Obstacle))
            {
                Draw(obstacle, Theme.OBSTACLE);
            }

            foreach (var fruit in game.Find(CellType.Fruit))
            {
                Draw(fruit, RandomFruit());
            }
        }

        private void DrawNewFruit()
        {
            drawnFruits.Remove(game.Head);
            foreach (var fruit in game.Find(CellType.Fruit).Where(f => !drawnFruits.Contains(f)))
            {
                Draw(fruit, RandomFruit());
            }
        }

        private string RandomFruit() => Theme.FRUITS[random.Next(Theme.FRUITS.Length)];

        private void Draw(Position position, string symbol)
        {
            if (game[position] == CellType.Fruit)
            {
                drawnFruits.Add(position);
            }

            // Cells are two characters wide
            Console.SetCursorPosition((position.X * 2) + 1, position.Y + 1);
            Console.Write(symbol.PastelBg(DARK_BROWN));
        }

        private void End(TickResult result)
        {
            var message = result switch
            {
                TickResult.HitWall => "Game is over. You just hit the wall",
                TickResult.HitSelf => "Game is over. Don't eat yourself!",
                TickResult.HitObstacle => "Game is over. You just hit an obstacle",
                _ => "You filled the whole board. You win!",
            };

            pickSound.Stop();
            Console.SetCursorPosition(0, Math.Max(scoreRow + 1, settings.BoardHeight + 1));
            Console.WriteLine(message.Pastel(result == TickResult.Won ? GREEN : RED));
            gameOverSound.PlaySync();
        }
    }
}
