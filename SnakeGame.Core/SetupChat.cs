using System.Text.Json;
using System.Text.RegularExpressions;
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

    /// <summary>The topics nobody has settled yet, in words.</summary>
    public IReadOnlyList<string> OpenTopics()
    {
        var open = new List<string>();
        if (!Speed.HasValue) open.Add("speed");
        if (!SnakeColor.HasValue) open.Add("snake color");
        if (!BoardColor.HasValue) open.Add("board style");
        if (!FruitsNumber.HasValue) open.Add("number of fruits");
        if (!(BoardHeight.HasValue || BoardWidth.HasValue)) open.Add("board size");
        if (!ObstaclesNumber.HasValue) open.Add("number of obstacles");
        return open;
    }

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
    /// <param name="defaults">What open topics get. The game's own defaults when null.</param>
    public GameSettings ToSettings(GameSettings? defaults = null)
    {
        defaults ??= new GameSettings();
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
                var settings = json.RootElement.Deserialize<SettingsDraft>(options)!;
                // Some models write the settings into the reply ("(fruitsNumber: 9)") instead of the fields: use them, and keep them out of the text
                return new ChatReply(Unwrap(text, ref settings), settings, raw);
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidOperationException("The model returned no usable answer.", e);
        }

        throw new InvalidOperationException("The model returned no usable answer.");
    }

    private static readonly Regex Leaked = new(
        @"\(?\s*\b(snakeColor|boardColor|boardHeight|boardWidth|fruitsNumber|obstaclesNumber|speed)\s*[:=]\s*""?([A-Za-z0-9]+)""?(\s*[,;]\s*)?",
        RegexOptions.IgnoreCase);

    /// <summary>Takes settings written into the reply as text, for the fields the answer left empty, and cuts them out of the text.</summary>
    private static string Unwrap(string text, ref SettingsDraft settings)
    {
        var found = settings;
        var matches = Leaked.Matches(text);
        if (matches.Count == 0)
        {
            return text;
        }

        foreach (Match match in matches)
        {
            var value = match.Groups[2].Value;
            int.TryParse(value, out var number);
            var isNumber = int.TryParse(value, out _);
            found = match.Groups[1].Value.ToLowerInvariant() switch
            {
                "snakecolor" when found.SnakeColor is null && Enum.TryParse<SnakeColor>(value, true, out var c) => found with { SnakeColor = c },
                "boardcolor" when found.BoardColor is null && Enum.TryParse<BoardStyle>(value, true, out var b) => found with { BoardColor = b },
                "speed" when found.Speed is null && Enum.TryParse<Speed>(value, true, out var v) => found with { Speed = v },
                "boardheight" when found.BoardHeight is null && isNumber => found with { BoardHeight = number },
                "boardwidth" when found.BoardWidth is null && isNumber => found with { BoardWidth = number },
                "fruitsnumber" when found.FruitsNumber is null && isNumber => found with { FruitsNumber = number },
                "obstaclesnumber" when found.ObstaclesNumber is null && isNumber => found with { ObstaclesNumber = number },
                _ => found,
            };
        }

        settings = found;
        // A whole "(fruitsNumber: 9, obstaclesNumber: 0)" goes first, so no bracket is left behind
        var clean = Regex.Replace(text, @"\(\s*(snakeColor|boardColor|boardHeight|boardWidth|fruitsNumber|obstaclesNumber|speed)\s*[:=][^()]*\)", " ", RegexOptions.IgnoreCase);
        clean = Leaked.Replace(clean, "");
        clean = Regex.Replace(clean, @"\s+", " ").Trim();
        return clean.Length > 0 ? clean : text;
    }
}
