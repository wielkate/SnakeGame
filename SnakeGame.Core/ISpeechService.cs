namespace SnakeGame.Core;

/// <summary>Turns speech into text and text into speech.</summary>
public interface ISpeechService
{
    /// <summary>What was said, trimmed. <paramref name="pcm"/> is 16 kHz mono 16-bit PCM.</summary>
    Task<string> TranscribeAsync(byte[] pcm, CancellationToken cancellationToken = default);

    /// <summary>The text spoken, as MP3 bytes.</summary>
    Task<byte[]> SpeakAsync(string text, CancellationToken cancellationToken = default);
}
