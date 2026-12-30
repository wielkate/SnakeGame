namespace SnakeGame;

/// <summary>
/// Snake's lines that never change, recorded in the default voice and shipped in Sounds, so they cost no
/// text-to-speech credits.
/// </summary>
internal static class RecordedLines
{
    private static readonly Dictionary<string, string> Files = new()
    {
        [MenuVoice.Welcome] = "welcome.mp3",
        [MenuVoice.Again] = "menu-retry.mp3",
        [ChatSession.Greeting] = "voice-mode-start.mp3",
    };

    /// <summary>The recording of the text as MP3 bytes, or null when there is none and it has to be synthesized.</summary>
    internal static async Task<byte[]?> Find(string text, CancellationToken cancellationToken, string? folder = null)
    {
        if (!Files.TryGetValue(text, out var name))
        {
            return null;
        }

        try
        {
            var file = Path.Combine(folder ?? Path.Combine(AppContext.BaseDirectory, "Sounds"), name);
            var audio = await File.ReadAllBytesAsync(file, cancellationToken);
            return audio.Length > 0 ? audio : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
