using System.Security.Cryptography;
using System.Text;

namespace SnakeGame.Core;

/// <summary>
/// Keeps the sound of the lines that never change in a folder, so each is paid for once and then played from disk.
/// Everything else goes to the service every time. A folder that cannot be used only means nothing is kept.
/// </summary>
/// <param name="variant">What changes how a line sounds, such as the model and the voice. Each variant has its own files.</param>
/// <param name="phrases">The lines worth keeping.</param>
public sealed class CachedSpeechService(ISpeechService inner, string folder, string variant, IEnumerable<string> phrases) : ISpeechService
{
    private readonly HashSet<string> phrases = new(phrases, StringComparer.Ordinal);

    public Task<string> TranscribeAsync(byte[] pcm, CancellationToken cancellationToken = default) =>
        inner.TranscribeAsync(pcm, cancellationToken);

    public async Task<byte[]> SpeakAsync(string text, CancellationToken cancellationToken = default)
    {
        if (!phrases.Contains(text))
        {
            return await inner.SpeakAsync(text, cancellationToken);
        }

        var file = Path.Combine(folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(variant + "\n" + text))) + ".mp3");
        if (await ReadAsync(file, cancellationToken) is { } kept)
        {
            return kept;
        }

        var audio = await inner.SpeakAsync(text, cancellationToken);
        await KeepAsync(file, audio, cancellationToken);
        return audio;
    }

    private static async Task<byte[]?> ReadAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            if (!File.Exists(file))
            {
                return null;
            }
            var audio = await File.ReadAllBytesAsync(file, cancellationToken);
            return audio.Length > 0 ? audio : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // Written aside and then moved, so a game that is closed halfway leaves no cut-off sound behind
    private async Task KeepAsync(string file, byte[] audio, CancellationToken cancellationToken)
    {
        var temporary = $"{file}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllBytesAsync(temporary, audio, cancellationToken);
            File.Move(temporary, file, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
