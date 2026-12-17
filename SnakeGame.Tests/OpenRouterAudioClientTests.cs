using System.Net;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Tests;

public class OpenRouterAudioClientTests
{
    private sealed class FakeHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public string? Key { get; private set; }
        public Uri? Url { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Key = request.Headers.Authorization!.ToString();
            Url = request.RequestUri;
            return answer();
        }
    }

    private static OpenRouterAudioClient NewClient(FakeHandler handler) => new(new HttpClient(handler), "test-key");

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json) };

    [Fact]
    public async Task Sends_the_recording_as_base64_pcm_and_returns_the_trimmed_transcript()
    {
        var handler = new FakeHandler(() => Json("""{ "text": "  fast green snake " }"""));
        var pcm = new byte[] { 1, 2, 3, 4 };

        var text = await NewClient(handler).TranscribeAsync(pcm);

        using var body = JsonDocument.Parse(handler.Body!);
        var audio = body.RootElement.GetProperty("input_audio");
        Assert.Equal("fast green snake", text);
        Assert.Equal("https://openrouter.ai/api/v1/audio/transcriptions", handler.Url!.ToString());
        Assert.Equal("Bearer test-key", handler.Key);
        Assert.Equal(OpenRouterAudioClient.DefaultTranscriptionModel, body.RootElement.GetProperty("model").GetString());
        Assert.Equal("pcm", audio.GetProperty("format").GetString());
        Assert.Equal(Convert.ToBase64String(pcm), audio.GetProperty("data").GetString());
    }

    [Fact]
    public async Task Transcription_without_a_text_field_is_an_error()
    {
        var handler = new FakeHandler(() => Json("{}"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => NewClient(handler).TranscribeAsync(new byte[] { 1 }));
    }

    [Fact]
    public async Task Asks_for_mp3_speech_and_returns_the_audio_bytes()
    {
        var audio = new byte[] { 9, 8, 7 };
        var handler = new FakeHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(audio) });

        var result = await NewClient(handler).SpeakAsync("Hello");

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal(audio, result);
        Assert.Equal("https://openrouter.ai/api/v1/audio/speech", handler.Url!.ToString());
        Assert.Equal(OpenRouterAudioClient.DefaultSpeechModel, body.RootElement.GetProperty("model").GetString());
        Assert.Equal("Hello", body.RootElement.GetProperty("input").GetString());
        Assert.Equal("mp3", body.RootElement.GetProperty("response_format").GetString());
    }

    [Fact]
    public async Task Empty_speech_is_an_error()
    {
        var handler = new FakeHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) });

        await Assert.ThrowsAsync<InvalidOperationException>(() => NewClient(handler).SpeakAsync("Hello"));
    }

    [Fact]
    public async Task An_error_keeps_the_message_OpenRouter_gave()
    {
        var handler = new FakeHandler(() => Json("""{ "error": { "message": "No auth credentials found" } }""", HttpStatusCode.Unauthorized));

        var e = await Assert.ThrowsAsync<HttpRequestException>(() => NewClient(handler).SpeakAsync("Hello"));

        Assert.Equal("HTTP 401: No auth credentials found", e.Message);
        Assert.Equal(HttpStatusCode.Unauthorized, e.StatusCode);
    }
}
