using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnakeGame.Core;

/// <summary>One message of the setup chat, as it is sent back to the model.</summary>
public sealed record ChatTurn(bool FromPlayer, string Text);

/// <summary>The settings the player has settled so far. Null means still open.</summary>
public sealed record SettingsDraft
{
    public const int TopicCount = 6;

    public SnakeColor? SnakeColor { get; init; }
    public BoardStyle? BoardColor { get; init; }
    public int? BoardHeight { get; init; }
    public int? BoardWidth { get; init; }
    public int? FruitsNumber { get; init; }
    public int? ObstaclesNumber { get; init; }
    public Speed? Speed { get; init; }

    /// <summary>How many topics are settled. Height and width together are one topic, the size.</summary>
    [JsonIgnore]
    public int SettledCount => new[]
    {
        SnakeColor.HasValue, BoardColor.HasValue, BoardHeight.HasValue || BoardWidth.HasValue,
        FruitsNumber.HasValue, ObstaclesNumber.HasValue, Speed.HasValue,
    }.Count(settled => settled);

    /// <summary>Takes what <paramref name="newer"/> says and keeps the rest.</summary>
    public SettingsDraft Merge(SettingsDraft newer) => new()
    {
        SnakeColor = newer.SnakeColor ?? SnakeColor,
        BoardColor = newer.BoardColor ?? BoardColor,
        BoardHeight = newer.BoardHeight ?? BoardHeight,
        BoardWidth = newer.BoardWidth ?? BoardWidth,
        FruitsNumber = newer.FruitsNumber ?? FruitsNumber,
        ObstaclesNumber = newer.ObstaclesNumber ?? ObstaclesNumber,
        Speed = newer.Speed ?? Speed,
    };

    /// <summary>
    /// What is settled and what is still open, in words for the model. The game knows this for sure,
    /// so the model is told instead of being left to remember (or to guess) it from the chat.
    /// </summary>
    public string Describe()
    {
        var settled = new List<string>();
        var open = new List<string>();

        void Topic(bool isSet, string name, string value) => (isSet ? settled : open).Add(isSet ? $"{name} {value}" : name);

        Topic(Speed.HasValue, "speed", $"{Speed}");
        Topic(SnakeColor.HasValue, "snake color", $"{SnakeColor}");
        Topic(BoardColor.HasValue, "board style", $"{BoardColor}");
        Topic(FruitsNumber.HasValue, "number of fruits", $"{FruitsNumber}");
        Topic(BoardHeight.HasValue || BoardWidth.HasValue, "board size", $"{ToSettings().BoardHeight} high, {ToSettings().BoardWidth} wide");
        Topic(ObstaclesNumber.HasValue, "number of obstacles", $"{ObstaclesNumber}");

        return $"Settled so far: {(settled.Count == 0 ? "nothing" : string.Join("; ", settled))}. " +
            $"Still open: {(open.Count == 0 ? "nothing" : string.Join(", ", open))}.";
    }

    /// <summary>Playable settings: open topics get the defaults and numbers are kept in range.</summary>
    public GameSettings ToSettings()
    {
        var defaults = new GameSettings();
        return new GameSettings
        {
            SnakeColor = SnakeColor ?? defaults.SnakeColor,
            BoardColor = BoardColor ?? defaults.BoardColor,
            BoardHeight = BoardHeight ?? defaults.BoardHeight,
            BoardWidth = BoardWidth ?? defaults.BoardWidth,
            FruitsNumber = FruitsNumber ?? defaults.FruitsNumber,
            ObstaclesNumber = ObstaclesNumber ?? defaults.ObstaclesNumber,
            Speed = Speed ?? defaults.Speed,
        }.Normalize();
    }
}

/// <summary>The model's answer in the setup chat: what to say, and the settings it heard.</summary>
public sealed record ChatReply(string Text, SettingsDraft Settings, string Raw)
{
    /// <exception cref="InvalidOperationException">The answer is not JSON with a reply in it.</exception>
    public static ChatReply Parse(string raw)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };

        try
        {
            using var json = JsonDocument.Parse(raw);
            var reply = json.RootElement.GetProperty("reply").GetString() ?? "";
            // The reply is printed to the console, so it must not carry escape codes or line breaks
            var text = new string(reply.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            if (text.Length > 0)
            {
                return new ChatReply(text, json.RootElement.Deserialize<SettingsDraft>(options)!, raw);
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidOperationException("The model returned no usable answer.", e);
        }

        throw new InvalidOperationException("The model returned no usable answer.");
    }
}
