namespace SnakeGame.Core;

public enum Direction { Up, Down, Left, Right }

public enum CellType { Free, Snake, Fruit, Obstacle }

public enum TickResult { Moved, AteFruit, HitWall, HitSelf, HitObstacle, Won }

/// <summary>A cell inside the walls. (0, 0) is the top-left free cell.</summary>
public readonly record struct Position(int X, int Y);
