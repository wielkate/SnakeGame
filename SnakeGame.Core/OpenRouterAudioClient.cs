using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>Turns speech into text and text into speech with the OpenRouter audio APIs.</summary>
public sealed class OpenRouterAudioClient : ISpeechService
{
    public const string DefaultTranscriptionModel = "fish-audio/transcribe-2-pro:free";
    public const string DefaultSpeechModel = "fish-audio/s3-pro:free";

    /// <summary>What <see cref="TranscribeAsync"/> expects: headerless signed 16-bit little-endian mono PCM at this rate.</summary>
    public const int PcmSampleRate = 16000;

    private const string TranscriptionEndpoint = "https://openrouter.ai/api/v1/audio/transcriptions";
    private const string SpeechEndpoint = "https://openrouter.ai/api/v1/audio/speech";

    private readonly HttpClient http;
    private readonly string apiKey;
    private readonly string transcriptionModel;
    private readonly string speechModel;

    public OpenRouterAudioClient(
        HttpClient http,
        string apiKey,
        string transcriptionModel = DefaultTranscriptionModel,
        string speechModel = DefaultSpeechModel)
    {
        this.http = http;
        this.apiKey = apiKey;
        this.transcriptionModel = transcriptionModel;
        this.speechModel = speechModel;
    }

    /// <summary>
    /// Returns what was said, trimmed; empty when nothing could be made out.
    /// <paramref name="pcm"/> is 16 kHz mono 16-bit PCM. Throws when OpenRouter answers with an error or no transcript.
    /// </summary>
    public async Task<string> TranscribeAsync(byte[] pcm, CancellationToken cancellationToken = default)
    {
        var payload = new
        {
            model = transcriptionModel,
            input_audio = new { data = Convert.ToBase64String(pcm), format = "pcm" },
        };

        var body = await PostAsync(TranscriptionEndpoint, payload, cancellationToken);
        try
        {
            using var json = JsonDocument.Parse(await body.ReadAsStringAsync(cancellationToken));
            return json.RootElement.GetProperty("text").GetString()?.Trim() ?? "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidOperationException("OpenRouter returned no transcript.", e);
        }
    }

    /// <summary>Returns the spoken text as MP3 bytes. Throws when OpenRouter answers with an error or no audio.</summary>
    public async Task<byte[]> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        var payload = new { model = speechModel, input = text, response_format = "mp3" };

        var body = await PostAsync(SpeechEndpoint, payload, cancellationToken);
        var audio = await body.ReadAsByteArrayAsync(cancellationToken);
        return audio.Length > 0 ? audio : throw new InvalidOperationException("OpenRouter returned no audio.");
    }

    private async Task<HttpContent> PostAsync(string endpoint, object payload, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = JsonContent.Create(payload) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Headers.Add("X-Title", "SnakeGame");

        // The content is read before the response is disposed, so keep it in memory
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        var content = new ByteArrayContent(await response.Content.ReadAsByteArrayAsync(cancellationToken));
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(Describe(response.StatusCode, await content.ReadAsStringAsync(cancellationToken)), null, response.StatusCode);
        }
        return content;
    }

    // OpenRouter says what is wrong in the body (a bad key, no credits, a busy free model), so keep it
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
}
