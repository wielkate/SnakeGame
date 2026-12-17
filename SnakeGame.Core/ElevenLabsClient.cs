using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace SnakeGame.Core;

/// <summary>Speech to text and text to speech with the ElevenLabs API.</summary>
public sealed class ElevenLabsClient : ISpeechService
{
    public const string DefaultTranscriptionModel = "scribe_v2";
    public const string DefaultSpeechModel = "eleven_flash_v2_5";
    public const string DefaultVoice = "JBFqnCBsd6RMkjVDRZzb";

    private const string BaseUrl = "https://api.elevenlabs.io/v1";

    private readonly HttpClient http;
    private readonly string apiKey;
    private readonly string transcriptionModel;
    private readonly string speechModel;
    private readonly string voice;

    public ElevenLabsClient(
        HttpClient http,
        string apiKey,
        string transcriptionModel = DefaultTranscriptionModel,
        string speechModel = DefaultSpeechModel,
        string voice = DefaultVoice)
    {
        this.http = http;
        this.apiKey = apiKey;
        this.transcriptionModel = transcriptionModel;
        this.speechModel = speechModel;
        this.voice = voice;
    }

    public async Task<string> TranscribeAsync(byte[] pcm, CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent
        {
            { new StringContent(transcriptionModel), "model_id" },
        };
        var file = new ByteArrayContent(Wav(pcm, OpenRouterAudioClient.PcmSampleRate));
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "speech.wav");

        var body = await PostAsync($"{BaseUrl}/speech-to-text", form, cancellationToken);
        try
        {
            using var json = JsonDocument.Parse(Encoding.UTF8.GetString(body));
            return json.RootElement.GetProperty("text").GetString()?.Trim() ?? "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidOperationException("ElevenLabs returned no transcript.", e);
        }
    }

    public async Task<byte[]> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        var url = $"{BaseUrl}/text-to-speech/{Uri.EscapeDataString(voice)}?output_format=mp3_44100_128";
        using var content = JsonContent.Create(new { text, model_id = speechModel });

        var audio = await PostAsync(url, content, cancellationToken);
        return audio.Length > 0 ? audio : throw new InvalidOperationException("ElevenLabs returned no audio.");
    }

    /// <summary>Wraps headerless 16-bit mono PCM in a WAV header, which is what the speech-to-text API reads.</summary>
    internal static byte[] Wav(byte[] pcm, int sampleRate)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + pcm.Length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(pcm.Length);
            writer.Write(pcm);
        }
        return stream.ToArray();
    }

    private async Task<byte[]> PostAsync(string url, HttpContent content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Add("xi-api-key", apiKey);

        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return response.IsSuccessStatusCode
            ? body
            : throw new HttpRequestException(Describe(response.StatusCode, Encoding.UTF8.GetString(body)), null, response.StatusCode);
    }

    // ElevenLabs puts the reason in detail.message ({"detail":{"status":...,"message":...}}) or detail as a string
    private static string Describe(HttpStatusCode status, string body)
    {
        string detail;
        try
        {
            using var json = JsonDocument.Parse(body);
            var d = json.RootElement.GetProperty("detail");
            detail = (d.ValueKind == JsonValueKind.Object ? d.GetProperty("message").GetString() : d.GetString()) ?? "";
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            detail = body.Trim();
        }

        detail = detail.Length > 300 ? detail[..300] : detail;
        return detail.Length == 0 ? $"HTTP {(int)status}" : $"HTTP {(int)status}: {detail}";
    }
}
