using System.Net;
using System.Text;
using System.Text.Json;
using SnakeGame.Core;

namespace SnakeGame.Tests;

public class ElevenLabsClientTests
{
    private sealed class FakeHandler(Func<HttpResponseMessage> answer) : HttpMessageHandler
    {
        public byte[]? Body { get; private set; }
        public string? Key { get; private set; }
        public Uri? Url { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            Key = request.Headers.GetValues("xi-api-key").Single();
            Url = request.RequestUri;
            return answer();
        }
    }

    private static ElevenLabsClient NewClient(FakeHandler handler) => new(new HttpClient(handler), "el-key");

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json) };

    [Fact]
    public async Task Uploads_the_recording_as_wav_and_returns_the_trimmed_transcript()
    {
        var handler = new FakeHandler(() => Json("""{ "text": " big board " }"""));

        var text = await NewClient(handler).TranscribeAsync(new byte[] { 1, 2, 3, 4 });

        var sent = Encoding.Latin1.GetString(handler.Body!);
        Assert.Equal("big board", text);
        Assert.Equal("https://api.elevenlabs.io/v1/speech-to-text", handler.Url!.ToString());
        Assert.Equal("el-key", handler.Key);
        Assert.Contains(ElevenLabsClient.DefaultTranscriptionModel, sent);
        Assert.Contains("RIFF", sent);
    }

    [Fact]
    public void Wav_header_describes_16_bit_mono_audio()
    {
        var wav = ElevenLabsClient.Wav(new byte[100], 16000);

        Assert.Equal(144, wav.Length);
        Assert.Equal(136, BitConverter.ToInt32(wav, 4));
        Assert.Equal(16000, BitConverter.ToInt32(wav, 24));
        Assert.Equal(100, BitConverter.ToInt32(wav, 40));
    }

    [Fact]
    public async Task Asks_for_mp3_in_the_chosen_voice_and_returns_the_audio()
    {
        var audio = new byte[] { 5, 6 };
        var handler = new FakeHandler(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(audio) });

        var result = await NewClient(handler).SpeakAsync("Hello");

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal(audio, result);
        Assert.Equal(
            $"https://api.elevenlabs.io/v1/text-to-speech/{ElevenLabsClient.DefaultVoice}?output_format=mp3_44100_128",
            handler.Url!.ToString());
        Assert.Equal("Hello", body.RootElement.GetProperty("text").GetString());
        Assert.Equal(ElevenLabsClient.DefaultSpeechModel, body.RootElement.GetProperty("model_id").GetString());
    }

    [Fact]
    public async Task An_error_keeps_the_message_ElevenLabs_gave()
    {
        var handler = new FakeHandler(() => Json("""{ "detail": { "status": "invalid_api_key", "message": "Invalid API key" } }""", HttpStatusCode.Unauthorized));

        var e = await Assert.ThrowsAsync<HttpRequestException>(() => NewClient(handler).SpeakAsync("Hello"));

        Assert.Equal("HTTP 401: Invalid API key", e.Message);
    }
}
