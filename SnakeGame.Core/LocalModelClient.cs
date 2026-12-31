using System.Text;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>Asks a model on this computer for a move, through the OpenAI-compatible API of Ollama or LM Studio.</summary>
public sealed class LocalModelClient(HttpClient http, string url = LocalModelClient.DefaultUrl, string model = LocalModelClient.DefaultModel)
{
    public const string DefaultUrl = "http://localhost:11434/v1"; // Ollama. LM Studio listens on port 1234.
    public const string DefaultModel = "qwen3.5:4b";
    public const string DefaultSecondModel = "gemma4:e4b";

    private const string Instructions =
        "You play Snake on a grid. x grows to the right and y grows downwards, so up lowers y and down raises it. " +
        "In the map H is your head, o your body, T your tail, F food, X an obstacle and . an empty cell. " +
        "There are walls just outside the map. Moving into a wall, an obstacle or your body ends the game. " +
        "Pick the next move to eat as much food as you can and stay alive.";

    /// <summary>One of <paramref name="allowed"/>, or null when the answer names none of them.</summary>
    /// <param name="hint">Added to the instructions, when not empty.</param>
    /// <exception cref="HttpRequestException">The server cannot be reached or answers with an error.</exception>
    public async Task<Direction?> ChooseAsync(string state, IReadOnlyList<Direction> allowed, CancellationToken cancellationToken = default, string hint = "")
    {
        var schema = new
        {
            type = "object",
            properties = new { move = new { type = "string", @enum = allowed.Select(Name).ToArray() } },
            required = new[] { "move" },
        };
        var payload = new
        {
            model,
            messages = new[] { new { role = "system", content = hint.Length == 0 ? Instructions : $"{Instructions} {hint}" }, new { role = "user", content = state } },
            response_format = new { type = "json_schema", json_schema = new { name = "move", strict = true, schema } },
            temperature = 0,
            max_tokens = 30,
            reasoning_effort = "none", // thinking takes seconds, and a move cannot wait
        };

        // A string body has a length header, which simpler servers need
        using var request = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        using var response = await http.PostAsync($"{url.TrimEnd('/')}/chat/completions", request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var detail = body.Trim();
            throw new HttpRequestException(
                $"HTTP {(int)response.StatusCode}: {detail[..Math.Min(detail.Length, 300)]}", null, response.StatusCode);
        }

        try
        {
            using var answer = JsonDocument.Parse(body);
            var content = answer.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
            using var json = JsonDocument.Parse(content ?? "");
            var move = json.RootElement.GetProperty("move").GetString();
            return allowed.Where(d => Name(d) == move).Cast<Direction?>().FirstOrDefault();
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or IndexOutOfRangeException or InvalidOperationException)
        {
            return null;
        }
    }

    internal static string Name(Direction direction) => direction.ToString().ToLowerInvariant();
}
