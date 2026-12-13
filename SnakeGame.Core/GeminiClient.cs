using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>What Gemini picked, plus the tokens it took. Token counts are 0 when the response has none.</summary>
public sealed record GeminiResult(GameSettings Settings, int PromptTokens, int OutputTokens, int ThoughtTokens);

/// <summary>Asks Gemini to turn a plain-language description into <see cref="GameSettings"/>.</summary>
public sealed class GeminiClient
{
    public const string DefaultModel = "gemini-2.5-flash-lite";

    private const string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";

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
    private readonly int attempts;

    /// <param name="attempts">Most requests sent per call. 1 turns retries off.</param>
    public GeminiClient(HttpClient http, string apiKey, string model = DefaultModel, TimeSpan? retryDelay = null, int attempts = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);

        this.http = http;
        this.apiKey = apiKey;
        this.model = model;
        this.retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(500);
        this.attempts = attempts;
    }

    /// <summary>
    /// Throws when Gemini stays unreachable, answers with an error, or returns no answer.
    /// An answer that cannot be read as settings gives the default settings.
    /// </summary>
    public async Task<GameSettings> GetSettingsAsync(string description, CancellationToken cancellationToken = default) =>
        (await GenerateAsync(description, cancellationToken)).Settings;

    /// <summary>Same as <see cref="GetSettingsAsync"/>, and also reports the tokens used.</summary>
    public async Task<GeminiResult> GenerateAsync(string description, CancellationToken cancellationToken = default) =>
        ReadResult(await PostAsync(description, cancellationToken));

    // Retries timeouts, dropped connections, 429 and 5xx. Other errors (bad key, bad request) fail at once.
    private async Task<string> PostAsync(string description, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var last = attempt == attempts;
            try
            {
                using var request = CreateRequest(description);
                using var response = await http.SendAsync(request, cancellationToken);
                if (last || !IsTransient(response.StatusCode))
                {
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return response.IsSuccessStatusCode
                        ? body
                        : throw new HttpRequestException(Describe(response.StatusCode, body), null, response.StatusCode);
                }
            }
            // A status code means EnsureSuccessStatusCode rejected the answer: not worth another try.
            // A cancelled token also surfaces as TaskCanceledException, and that must stop the call.
            catch (Exception e) when (!last && !cancellationToken.IsCancellationRequested
                && e is HttpRequestException { StatusCode: null } or TaskCanceledException)
            {
            }

            await Task.Delay(retryDelay * attempt, cancellationToken);
        }
    }

    // Gemini says what is wrong in the body (a bad key, a schema it rejects), so keep it: "HTTP 400: API key not valid..."
    private static string Describe(HttpStatusCode status, string body)
    {
        string detail;
        try
        {
            using var json = JsonDocument.Parse(body);
            detail = json.RootElement.GetProperty("error").GetProperty("message").GetString() ?? "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            detail = body.Trim();
        }

        detail = detail.Length > 300 ? detail[..300] : detail;
        return detail.Length == 0 ? $"HTTP {(int)status}" : $"HTTP {(int)status}: {detail}";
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

    // A blocked or empty answer has no candidates, so report it instead of silently using defaults.
    // Usage is optional: a response without it still counts as an answer.
    private static GeminiResult ReadResult(string json)
    {
        try
        {
            using var body = JsonDocument.Parse(json);
            var root = body.RootElement;
            var text = root
                .GetProperty("candidates")[0]
                .GetProperty("content")
                .GetProperty("parts")[0]
                .GetProperty("text")
                .GetString();

            int Tokens(string name) =>
                root.TryGetProperty("usageMetadata", out var usage) && usage.TryGetProperty(name, out var count) ? count.GetInt32() : 0;

            return new GeminiResult(
                GameSettings.Parse(text ?? throw new KeyNotFoundException()),
                Tokens("promptTokenCount"),
                Tokens("candidatesTokenCount"),
                Tokens("thoughtsTokenCount"));
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new InvalidOperationException("Gemini returned no usable answer.", e);
        }
    }

    private static object Number(Limits limits) => new { type = "INTEGER", minimum = limits.Min, maximum = limits.Max };

    private static object Choice<T>() where T : struct, Enum => new { type = "STRING", @enum = Enum.GetNames<T>() };
}
