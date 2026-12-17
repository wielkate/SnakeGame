using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// The microphone and the speakers on Windows, through the system's own audio drivers (NAudio).
/// Nothing has to be installed, which is how the game always worked there. Only used on Windows.
/// </summary>
internal sealed class WindowsAudio : IDisposable
{
    private WaveInEvent? input;
    private WaveOutEvent? output;

    internal bool Listening => input != null;

    /// <summary>Starts recording 16 kHz mono PCM. <paramref name="received"/> gets every piece as it comes.</summary>
    /// <param name="chosen">A device number or part of a device name, or empty for the first microphone.</param>
    internal void StartListening(string? chosen, Action<byte[], int> received)
    {
        var names = Enumerable.Range(0, WaveInEvent.DeviceCount)
            .Select(device => WaveInEvent.GetCapabilities(device).ProductName)
            .ToList();
        var microphone = new WaveInEvent
        {
            DeviceNumber = DeviceNumber(chosen, names),
            WaveFormat = new WaveFormat(OpenRouterAudioClient.PcmSampleRate, 16, 1),
            BufferMilliseconds = 50,
        };
        microphone.DataAvailable += (_, e) => received(e.Buffer, e.BytesRecorded);
        try
        {
            microphone.StartRecording();
        }
        catch (Exception e)
        {
            microphone.Dispose();
            var found = names.Count == 0 ? "Windows found no microphone." : $"Found: {string.Join(", ", names)}.";
            throw new InvalidOperationException($"{e.Message} {found} Pick one with: snake-game set microphone <name or number>");
        }
        input = microphone;
    }

    internal void StopListening()
    {
        var microphone = input;
        input = null;
        if (microphone == null)
        {
            return;
        }
        try
        {
            microphone.StopRecording();
        }
        catch (Exception e) when (e is InvalidOperationException or ObjectDisposedException)
        {
        }
        microphone.Dispose();
    }

    /// <summary>Plays the mp3 and returns when it is over or <see cref="StopSpeaking"/> was called.</summary>
    /// <param name="leadIn">Silence in front of the sound, so a headset that wakes up late does not swallow the first word.</param>
    /// <param name="started">Called when the sound begins to play.</param>
    internal async Task Play(byte[] mp3, TimeSpan leadIn, Action? started, CancellationToken cancellationToken)
    {
        using var reader = new Mp3FileReader(new MemoryStream(mp3));
        using var player = new WaveOutEvent();
        var done = new TaskCompletionSource<bool>();
        player.PlaybackStopped += (_, _) => done.TrySetResult(true);
        player.Init(new SampleToWaveProvider16(new OffsetSampleProvider(reader.ToSampleProvider()) { DelayBy = leadIn }));
        output = player;
        player.Play();
        started?.Invoke();
        using (cancellationToken.Register(() => player.Stop()))
        {
            await done.Task;
        }
        output = null;
    }

    internal void StopSpeaking() => output?.Stop();

    public void Dispose()
    {
        StopSpeaking();
        StopListening();
    }

    /// <summary>
    /// The device to record from: a number as it is, a name by the part of it that was given, and the first one
    /// when nothing was chosen. Throws, saying which devices there are, when the name matches none.
    /// </summary>
    internal static int DeviceNumber(string? chosen, IReadOnlyList<string> names)
    {
        if (string.IsNullOrWhiteSpace(chosen))
        {
            return 0;
        }
        if (int.TryParse(chosen, out var number))
        {
            return number;
        }
        var index = names.ToList().FindIndex(name => name.Contains(chosen.Trim(), StringComparison.OrdinalIgnoreCase));
        return index >= 0
            ? index
            : throw new InvalidOperationException(
                $"No microphone matches '{chosen}'. " + (names.Count == 0 ? "Windows found none." : $"Found: {string.Join(", ", names)}."));
    }
}
