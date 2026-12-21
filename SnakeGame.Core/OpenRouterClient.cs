using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>What the model picked, plus the tokens it took. Token counts are 0 when the response has none.</summary>
public sealed record OpenRouterResult(GameSettings Settings, int PromptTokens, int OutputTokens, int ThoughtTokens);

/// <summary>What the model said in the setup chat, plus the tokens it took. Token counts are 0 when the response has none.</summary>
public sealed record OpenRouterChatResult(ChatReply Reply, int PromptTokens, int OutputTokens, int ThoughtTokens);

/// <summary>Asks a model on OpenRouter to turn a plain-language description into <see cref="GameSettings"/>.</summary>
public sealed class OpenRouterClient
{
    public const string DefaultModel = "google/gemini-2.5-flash-lite";

    private const string Endpoint = "https://openrouter.ai/api/v1/chat/completions";

    private static readonly GameSettings Defaults = new();

    // Sent apart from the user's text, so the description cannot rewrite them
    private static readonly string Instructions =
        "You are a Snake game configurator. Extract the game settings from the user's description. " +
        $"For any setting the user does not mention, use the default: {Defaults.SnakeColor} snake, " +
        $"{Defaults.BoardColor} board, {Defaults.BoardHeight} high, {Defaults.BoardWidth} wide, " +
        $"{Defaults.FruitsNumber} fruits, {Defaults.ObstaclesNumber} obstacles, {Defaults.Speed} speed. " +
        "A square board has equal height and width.";

    // The ranges and choices come from GameSettings, so the model can't be told something the game rejects
    private static readonly Dictionary<string, object> SettingFields = new()
    {
        ["snakeColor"] = Choice<SnakeColor>(),
        ["boardColor"] = Choice<BoardStyle>(),
        ["boardHeight"] = Number(GameSettings.HeightRange),
        ["boardWidth"] = Number(GameSettings.WidthRange),
        ["fruitsNumber"] = Number(GameSettings.FruitsRange),
        ["obstaclesNumber"] = Number(GameSettings.ObstaclesRange),
        ["speed"] = Choice<Speed>(),
    };

    private static readonly object Schema = new { type = "object", properties = SettingFields, required = SettingFields.Keys };

    private static readonly string ChatInstructions =
        "You are Snake, a friendly guide who sets up a Snake game by chatting with the player. " +
        "There are six topics: speed, snake color, board style, number of fruits, board size (height and width) and number of obstacles. " +
        "Put a setting in your answer only when the player has stated or changed it, or asked you to choose it. " +
        "Never fill in a setting the player has not talked about. A square board has equal height and width. " +
        $"The game accepts a board {GameSettings.HeightRange.Min} to {GameSettings.HeightRange.Max} high and " +
        $"{GameSettings.WidthRange.Min} to {GameSettings.WidthRange.Max} wide, {GameSettings.FruitsRange.Min} to {GameSettings.FruitsRange.Max} fruits " +
        $"and {GameSettings.ObstaclesRange.Min} to {GameSettings.ObstaclesRange.Max} obstacles. " +
        $"The smallest board is {GameSettings.HeightRange.Min} by {GameSettings.WidthRange.Min}. When the player asks for more or less, " +
        "give the nearest number the game accepts, in your answer and in your reply, and never name a size or number outside these ranges. " +
        "Zero is an answer too: when the player wants no obstacles, put obstaclesNumber 0 in your answer. " +
        "Settings go only into the JSON fields (speed, snakeColor, boardColor, boardHeight, boardWidth, fruitsNumber, obstaclesNumber), never into the reply text: " +
        "the reply is read aloud, so it never contains field names, brackets or code. " +
        "A setting is set only when its field is in your answer or in the list the game gives you below: never say that something is set " +
        "unless you filled its field in this very turn or it is in that list. " +
        "In reply, confirm briefly and ask about at most two topics that are still open. " +
        "Say the game is ready only when nothing is left open after this answer. " +
        "Reply in plain text of at most two short sentences. Stick to setting up the game.";

    private static readonly object ChatSchema = new
    {
        type = "object",
        properties = new Dictionary<string, object>(SettingFields) { ["reply"] = new { type = "string" } },
        required = new[] { "reply" },
    };

    private readonly HttpClient http;
    private readonly string apiKey;
    private readonly string model;
    private readonly TimeSpan retryDelay;
    private readonly int attempts;

    /// <param name="model">An OpenRouter model id, such as <c>google/gemini-2.5-flash-lite</c>.</param>
    /// <param name="attempts">Most requests sent per call. 1 turns retries off.</param>
    public OpenRouterClient(HttpClient http, string apiKey, string model = DefaultModel, TimeSpan? retryDelay = null, int attempts = 3)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(attempts, 1);

        this.http = http;
        this.apiKey = apiKey;
        this.model = model;
        this.retryDelay = retryDelay ?? TimeSpan.FromMilliseconds(500);
        this.attempts = attempts;
    }

    /// <summary>
    /// Throws when OpenRouter stays unreachable, answers with an error, or returns no answer.
    /// An answer that cannot be read as settings gives the default settings.
    /// </summary>
    public async Task<GameSettings> GetSettingsAsync(string description, CancellationToken cancellationToken = default) =>
        (await GenerateAsync(description, cancellationToken)).Settings;

    /// <summary>Same as <see cref="GetSettingsAsync"/>, and also reports the tokens used.</summary>
    public async Task<OpenRouterResult> GenerateAsync(string description, CancellationToken cancellationToken = default) =>
        ReadResult(await AskAsync(Instructions, new[] { Message("user", description) }, "game_settings", Schema, cancellationToken));

    /// <summary>
    /// Answers the last message of a setup chat. <paramref name="history"/> holds the whole chat so far and ends with the player.
    /// Throws like <see cref="GetSettingsAsync"/>, and also when the answer has no reply to show.
    /// </summary>
    /// <param name="settled">What the game has settled so far, told to the model so it cannot claim more than is set.</param>
    public async Task<ChatReply> ChatAsync(IReadOnlyList<ChatTurn> history, SettingsDraft? settled = null, CancellationToken cancellationToken = default) =>
        (await ChatWithUsageAsync(history, settled, cancellationToken)).Reply;

    /// <summary>Same as <see cref="ChatAsync"/>, and also reports the tokens used.</summary>
    public async Task<OpenRouterChatResult> ChatWithUsageAsync(IReadOnlyList<ChatTurn> history, SettingsDraft? settled = null, CancellationToken cancellationToken = default)
    {
        var messages = history.Select(turn => Message(turn.FromPlayer ? "user" : "assistant", turn.Text)).ToArray();
        var body = await AskAsync($"{ChatInstructions} {(settled ?? new SettingsDraft()).Describe()}", messages, "setup_chat_reply", ChatSchema, cancellationToken);
        var reply = ChatReply.Parse(ReadText(body));
        var (prompt, output, thoughts) = ReadUsage(body);
        return new OpenRouterChatResult(reply, prompt, output, thoughts);
    }

    // Some models, mostly free ones, have JSON mode but no structured output, and OpenRouter answers 404.
    // Those are asked again for plain JSON, with the schema written into the instructions.
    private async Task<string> AskAsync(string instructions, object[] messages, string schemaName, object schema, CancellationToken cancellationToken)
    {
        try
        {
            var format = new { type = "json_schema", json_schema = new { name = schemaName, strict = false, schema } };
            return await PostAsync(Payload(instructions, messages, format), cancellationToken);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound && e.Message.Contains("requested parameters"))
        {
            var described = $"{instructions} Answer with one JSON object only, matching this JSON schema: {JsonSerializer.Serialize(schema)}";
            return await PostAsync(Payload(described, messages, new { type = "json_object" }), cancellationToken);
        }
    }

    // Retries timeouts, dropped connections, 408, 429 and 5xx. Other errors (bad key, bad request) fail at once.
    private async Task<string> PostAsync(object payload, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            var last = attempt == attempts;
            try
            {
                using var request = CreateRequest(payload);
                using var response = await http.SendAsync(request, cancellationToken);
                if (last || !IsTransient(response.StatusCode))
                {
                    var body = await response.Content.ReadAsStringAsync(cancellationToken);
                    return response.IsSuccessStatusCode
                        ? body
                        : throw new HttpRequestException(Describe(response.StatusCode, body), null, response.StatusCode);
                }
            }
            // A status code means the answer was rejected: not worth another try.
            // A cancelled token also surfaces as TaskCanceledException, and that must stop the call.
            catch (Exception e) when (!last && !cancellationToken.IsCancellationRequested
                && e is HttpRequestException { StatusCode: null } or TaskCanceledException)
            {
            }

            await Task.Delay(retryDelay * attempt, cancellationToken);
        }
    }

    // OpenRouter says what is wrong in the body (a bad key, no credits, a schema it rejects), so keep it: "HTTP 401: No auth credentials found"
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

    private static object Message(string role, string content) => new { role, content };

    // The instructions travel apart from what the player typed, as the system message.
    // require_parameters keeps OpenRouter from routing to a provider that would ignore the response format.
    private object Payload(string instructions, object[] messages, object format) => new
    {
        model,
        messages = messages.Prepend(Message("system", instructions)).ToArray(),
        response_format = format,
        provider = new { require_parameters = true },
    };

    private HttpRequestMessage CreateRequest(object payload)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add("X-Title", "SnakeGame");
        return request;
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;

    // A blocked or empty answer has no choices or no content, so report it instead of silently using defaults
    private static string ReadText(string json)
    {
        try
        {
            using var body = JsonDocument.Parse(json);
            return body.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString() ?? throw new KeyNotFoundException();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            throw new InvalidOperationException("OpenRouter returned no usable answer.", e);
        }
    }

    private static OpenRouterResult ReadResult(string json)
    {
        var text = ReadText(json);
        var (prompt, output, thoughts) = ReadUsage(json);
        return new OpenRouterResult(GameSettings.Parse(text), prompt, output, thoughts);
    }

    // Usage is optional: a response without it still counts as an answer.
    // completion_tokens already includes the reasoning tokens, so they are split out to be priced like the output.
    private static (int Prompt, int Output, int Thoughts) ReadUsage(string json)
    {
        using var body = JsonDocument.Parse(json);

        int Count(JsonElement from, string name) =>
            from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var count) && count.ValueKind == JsonValueKind.Number
                ? count.GetInt32()
                : 0;

        var usage = body.RootElement.TryGetProperty("usage", out var u) ? u : default;
        var thoughts = usage.ValueKind == JsonValueKind.Object && usage.TryGetProperty("completion_tokens_details", out var details)
            ? Count(details, "reasoning_tokens")
            : 0;

        return (Count(usage, "prompt_tokens"), Math.Max(0, Count(usage, "completion_tokens") - thoughts), thoughts);
    }

    private static object Number(Limits limits) => new { type = "integer", minimum = limits.Min, maximum = limits.Max };

    private static object Choice<T>() where T : struct, Enum => new { type = "string", @enum = Enum.GetNames<T>() };
}
