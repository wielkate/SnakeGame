using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnakeGame.Core;

public enum SnakeColor { White, Green, Violet }

public enum BoardStyle { Dim, Normal, Bright }

public enum Speed { Slow, Medium, Fast }

public readonly record struct Limits(int Min, int Max)
{
    public int Clamp(int value) => Math.Clamp(value, Min, Max);
}

public record GameSettings
{
    public static readonly Limits HeightRange = new(15, 28);
    public static readonly Limits WidthRange = new(15, 26);
    public static readonly Limits FruitsRange = new(1, 9);
    public static readonly Limits ObstaclesRange = new(0, 10);

    public SnakeColor SnakeColor { get; init; } = SnakeColor.Green;
    public BoardStyle BoardColor { get; init; } = BoardStyle.Dim;
    public int BoardHeight { get; init; } = 20;
    public int BoardWidth { get; init; } = 25;
    public int FruitsNumber { get; init; } = 5;
    public int ObstaclesNumber { get; init; } = 5;
    public Speed Speed { get; init; } = Speed.Fast;

    /// <summary>Brings every value into its allowed range.</summary>
    public GameSettings Normalize() => this with
    {
        BoardHeight = HeightRange.Clamp(BoardHeight),
        BoardWidth = WidthRange.Clamp(BoardWidth),
        FruitsNumber = FruitsRange.Clamp(FruitsNumber),
        ObstaclesNumber = ObstaclesRange.Clamp(ObstaclesNumber),
        SnakeColor = Enum.IsDefined(SnakeColor) ? SnakeColor : SnakeColor.Green,
        BoardColor = Enum.IsDefined(BoardColor) ? BoardColor : BoardStyle.Dim,
        Speed = Enum.IsDefined(Speed) ? Speed : Speed.Fast,
    };

    /// <summary>Reads a model's answer. Anything unreadable gives the default settings.</summary>
    public static GameSettings Parse(string? response)
    {
        var start = response?.IndexOf('{') ?? -1;
        var end = response?.LastIndexOf('}') ?? -1;
        if (start < 0 || end < start)
        {
            return new GameSettings();
        }

        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };

        try
        {
            var json = response![start..(end + 1)];
            return JsonSerializer.Deserialize<GameSettings>(json, options)?.Normalize() ?? new GameSettings();
        }
        catch (JsonException)
        {
            return new GameSettings();
        }
    }
}
