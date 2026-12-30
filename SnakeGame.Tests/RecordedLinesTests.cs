namespace SnakeGame.Tests;

public sealed class RecordedLinesTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("snake-lines-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public async Task Each_fixed_line_has_its_own_file()
    {
        File.WriteAllBytes(Path.Combine(folder, "welcome.mp3"), [1]);
        File.WriteAllBytes(Path.Combine(folder, "menu-retry.mp3"), [2]);
        File.WriteAllBytes(Path.Combine(folder, "voice-mode-start.mp3"), [3]);

        Assert.Equal([1], await RecordedLines.Find(MenuVoice.Welcome, default, folder));
        Assert.Equal([2], await RecordedLines.Find(MenuVoice.Again, default, folder));
        Assert.Equal([3], await RecordedLines.Find(ChatSession.Greeting, default, folder));
    }

    [Fact]
    public async Task Other_text_has_no_recording()
    {
        Assert.Null(await RecordedLines.Find("An answer from the AI.", default, folder));
    }

    [Fact]
    public async Task A_missing_or_empty_file_leaves_the_line_to_be_synthesized()
    {
        Assert.Null(await RecordedLines.Find(MenuVoice.Welcome, default, folder));

        File.WriteAllBytes(Path.Combine(folder, "welcome.mp3"), []);

        Assert.Null(await RecordedLines.Find(MenuVoice.Welcome, default, folder));
    }
}
