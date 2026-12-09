using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>Asks Gemini to turn a plain-language description into <see cref="GameSettings"/>.</summary>
public sealed class GeminiClient
{
    public const string DefaultModel = "gemini-2.5-flash-lite";

    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";
    private const int Attempts = 3;

    private static readonly GameSettings Defaults = new();

    // Sent apart from the user's text, so the description cannot rewrite them
    private static readonly string Instructions =
        "You are a Snake game configurator. Extract the game settings from the user's description. " +
        $"For any setting the user does not mention, use the default: {Defaults.SnakeColor} snake, " +
        $"{Defaults.BoardColor} board, {Defaults.BoardHeight} high, {Defaults.BoardWidth} wide, " +
        $"{Defaults.FruitsNumber} fruits, {Defaults.ObstaclesNumber} obstacles, {Defaults.Speed} speed. " +
        "A square board has equal height and width.";

    // The ranges and choices come from GameSettings, so the model can't be told something the game rejects
    private static readonly object Schema = new
    {
        type = "OBJECT",
        properties = new
        {
            snakeColor = Choice<SnakeColor>(),
            boardColor = Choice<BoardStyle>(),
            boardHeight = Number(GameSettings.HeightRange),
            boardWidth = Number(GameSettings.WidthRange),
            fruitsNumber = Number(GameSettings.FruitsRange),
            obstaclesNumber = Number(GameSettings.ObstaclesRange),
            speed = Choice<Speed>(),
        },
        required = new[]
        {
            "snakeColor", "boardColor", "boardHeight", "boardWidth", "fruitsNumber", "obstaclesNumber", "speed",
        },
    };

    private readonly HttpClient http;
    private readonly string apiKey;
    private readonly string model;
    private readonly TimeSpan retryDelay;

    public GeminiClient(HttpClient http, string apiKey, string model = DefaultModel, TimeSpan? retryDelay = null)
    {
        this.http = http;
        this.apiKey = apiKey;
        this.model = model;
        this.retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(500);
    }

    /// <summary>
    /// Throws when Gemini stays unreachable, answers with an error, or returns no answer.
    /// An answer that cannot be read as settings gives the default settings.
    /// </summary>
    public async Task<GameSettings> GetSettingsAsync(string description) =>
        GameSettings.Parse(ReadText(await PostAsync(description)));

    // Retries timeouts, dropped connections, 429 and 5xx. Other errors (bad key, bad request) fail at once.
    private async Task<string> PostAsync(string description)
    {
        for (var attempt = 1; ; attempt++)
        {
            var last = attempt == Attempts;
            try
            {
                using var request = CreateRequest(description);
                using var response = await http.SendAsync(request);
                if (last || !IsTransient(response.StatusCode))
                {
                    response.EnsureSuccessStatusCode();
                    return await response.Content.ReadAsStringAsync();
                }
            }
            // A status code means EnsureSuccessStatusCode rejected the answer: not worth another try
            catch (Exception e) when (!last && e is HttpRequestException { StatusCode: null } or TaskCanceledException)
            {
            }

            await Task.Delay(retryDelay * attempt);
        }
    }

    private HttpRequestMessage CreateRequest(string description)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/{model}:generateContent")
        {
            Content = JsonContent.Create(new
            {
                systemInstruction = new { parts = new[] { new { text = Instructions } } },
                contents = new[] { new { parts = new[] { new { text = description } } } },
                generationConfig = new { responseMimeType = "application/json", responseSchema = Schema },
            }),
        };
        request.Headers.Add("x-goog-api-key", apiKey);
        return request;
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status == HttpStatusCode.TooManyRequests || (int)status >= 500;

    // A blocked or empty answer has no candidates, so report it instead of silently using defaults
    private static string ReadText(string json)
    {
        try
        {
            using var body = JsonDocument.Parse(json);
            return body.RootElement
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString() ?? throw new KeyNotFoundException();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new InvalidOperationException("Gemini returned no usable answer.", e);
        }
    }

    private static object Number(Limits limits) => new { type = "INTEGER", minimum = limits.Min, maximum = limits.Max };

    private static object Choice<T>() where T : struct, Enum => new { type = "STRING", @enum = Enum.GetNames<T>() };
}
