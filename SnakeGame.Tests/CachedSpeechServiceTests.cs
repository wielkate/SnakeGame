using SnakeGame.Core;

namespace SnakeGame.Tests;

public sealed class CachedSpeechServiceTests : IDisposable
{
    private const string Line = "Hey there!";

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"snake-voice-{Guid.NewGuid():N}");
    private readonly FakeSpeech inner = new();

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
        File.Delete(folder);
    }

    private CachedSpeechService Cached(string variant = "voice-a") => new(inner, folder, variant, [Line]);

    [Fact]
    public async Task A_fixed_line_is_synthesized_once_even_across_runs()
    {
        var first = await Cached().SpeakAsync(Line);
        var second = await Cached().SpeakAsync(Line);

        Assert.Equal(first, second);
        Assert.Equal(1, inner.Spoken);
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public async Task Another_voice_gets_its_own_sound()
    {
        await Cached("voice-a").SpeakAsync(Line);
        await Cached("voice-b").SpeakAsync(Line);

        Assert.Equal(2, inner.Spoken);
    }

    [Fact]
    public async Task Other_text_is_not_kept()
    {
        await Cached().SpeakAsync("An answer from the AI.");
        await Cached().SpeakAsync("An answer from the AI.");

        Assert.Equal(2, inner.Spoken);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task An_empty_file_is_replaced()
    {
        await Cached().SpeakAsync(Line);
        var file = Assert.Single(Directory.GetFiles(folder));
        File.WriteAllBytes(file, []);

        var audio = await Cached().SpeakAsync(Line);

        Assert.NotEmpty(audio);
        Assert.Equal(audio, File.ReadAllBytes(file));
    }

    [Fact]
    public async Task A_folder_that_cannot_be_made_does_not_stop_the_voice()
    {
        File.WriteAllText(folder, "a file where the folder should be");

        Assert.NotEmpty(await Cached().SpeakAsync(Line));
    }

    [Fact]
    public async Task A_failure_is_not_kept()
    {
        inner.Fail = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => Cached().SpeakAsync(Line));
        inner.Fail = false;

        Assert.NotEmpty(await Cached().SpeakAsync(Line));
        Assert.Equal(2, inner.Spoken);
    }

    private sealed class FakeSpeech : ISpeechService
    {
        public int Spoken { get; private set; }
        public bool Fail { get; set; }

        public Task<string> TranscribeAsync(byte[] pcm, CancellationToken cancellationToken = default) => Task.FromResult("");

        public Task<byte[]> SpeakAsync(string text, CancellationToken cancellationToken = default)
        {
            Spoken++;
            return Fail ? throw new HttpRequestException("no") : Task.FromResult(new byte[] { 1, 2, (byte)Spoken });
        }
    }
}
