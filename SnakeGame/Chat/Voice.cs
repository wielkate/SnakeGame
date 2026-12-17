using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// The microphone and the speakers, plus the calls that turn speech into text and back. The microphone is read through
/// ffmpeg and the answers are played with ffplay (or afplay on macOS), so the same code runs on Windows, macOS and Linux.
/// </summary>
internal sealed class Voice(Services services) : IDisposable
{
    private const int FrameBytes = OpenRouterAudioClient.PcmSampleRate / 20 * 2; // 50 ms of 16-bit mono

    // Speakers and headsets need a moment to wake up once they are given sound, and the start of the first word is lost
    // to it. This much silence goes in front of every answer, so the word is not.
    private const int LeadInMilliseconds = 1200;

    private readonly object gate = new();
    private MemoryStream? recording;
    private Process? microphone;
    private Process? speaker;
    private long dropped; // bytes forgotten from the start of the recording
    private volatile float level;

    internal bool Listening => microphone != null;

    /// <summary>How loud it is at the microphone right now, from 0 to 1.</summary>
    internal float Level => level;

    /// <summary>Where the recording is now, counted from when listening started and not reset by <see cref="Forget"/>.</summary>
    internal long Position
    {
        get
        {
            lock (gate)
            {
                return dropped + (recording?.Length ?? 0);
            }
        }
    }

    /// <summary>Starts recording. Throws, with what to do about it, when ffmpeg or the microphone is missing.</summary>
    internal void StartListening()
    {
        var ffmpeg = Tools.Find("ffmpeg")
            ?? throw new InvalidOperationException("Voice needs ffmpeg (https://ffmpeg.org/download.html), and it is not installed.");

        var failures = new List<string>();
        foreach (var input in MicrophoneInputs(ffmpeg, services.Lookup("microphone")?.Value))
        {
            var errors = new StringBuilder();
            var process = StartCapture(ffmpeg, input, errors);
            if (process == null)
            {
                failures.Add("ffmpeg could not be started.");
                continue;
            }

            // A wrong device or format makes ffmpeg quit at once
            if (!process.WaitForExit(700))
            {
                BeginRecording(process);
                return;
            }
            lock (errors)
            {
                failures.Add(LastLine(errors.ToString()));
            }
        }

        throw new InvalidOperationException(
            $"No microphone: {failures.LastOrDefault(f => f.Length > 0) ?? "ffmpeg found no input"}. " +
            "Pick one with: snake-game set microphone <name>");
    }

    /// <summary>Stops recording and returns what was heard as 16 kHz mono PCM.</summary>
    internal byte[] StopListening()
    {
        var input = microphone;
        microphone = null;
        Tools.Kill(input);
        input?.Dispose();
        level = 0;
        lock (gate)
        {
            var pcm = recording?.ToArray() ?? Array.Empty<byte>();
            recording = null;
            dropped = 0;
            return pcm;
        }
    }

    /// <summary>What was recorded from <paramref name="position"/> on, as 16 kHz mono PCM.</summary>
    internal byte[] Since(long position)
    {
        lock (gate)
        {
            if (recording == null)
            {
                return Array.Empty<byte>();
            }
            var all = recording.GetBuffer();
            var from = (int)Math.Clamp(position - dropped, 0, recording.Length);
            var pcm = new byte[recording.Length - from];
            Buffer.BlockCopy(all, from, pcm, 0, pcm.Length);
            return pcm;
        }
    }

    /// <summary>Throws away what was recorded before <paramref name="position"/>, so listening can go on for hours.</summary>
    internal void Forget(long position)
    {
        lock (gate)
        {
            if (recording == null || position <= dropped)
            {
                return;
            }
            var skip = (int)Math.Min(position - dropped, recording.Length);
            var keep = new byte[recording.Length - skip];
            Buffer.BlockCopy(recording.GetBuffer(), skip, keep, 0, keep.Length);
            recording.SetLength(0);
            recording.Write(keep, 0, keep.Length);
            dropped += skip;
        }
    }

    /// <summary>What was said in the recording, or an empty string when nothing could be made out.</summary>
    internal Task<string> Transcribe(byte[] pcm, CancellationToken cancellationToken) =>
        services.Speech().TranscribeAsync(pcm, cancellationToken);

    /// <summary>Reads the text aloud and returns when it has been spoken or <see cref="StopSpeaking"/> was called.</summary>
    /// <param name="started">Called when the sound begins to play.</param>
    internal async Task Speak(string text, CancellationToken cancellationToken, Action? started = null)
    {
        var mp3 = await services.Speech().SpeakAsync(text, cancellationToken);
        var file = Path.Combine(Path.GetTempPath(), $"snake-{Guid.NewGuid():N}.mp3");
        await File.WriteAllBytesAsync(file, mp3, cancellationToken);
        try
        {
            var player = StartPlayer(file)
                ?? throw new InvalidOperationException("No player for the voice. Install ffmpeg, which brings ffplay.");
            speaker = player;
            started?.Invoke();
            using (cancellationToken.Register(() => Tools.Kill(player)))
            {
                await player.WaitForExitAsync(CancellationToken.None);
            }
            speaker = null;
            player.Dispose();
        }
        finally
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException)
            {
            }
        }
    }

    internal void StopSpeaking() => Tools.Kill(speaker);

    public void Dispose()
    {
        StopSpeaking();
        StopListening();
    }

    /// <summary>The root mean square of 16-bit samples, from 0 to 1.</summary>
    internal static float Loudness(byte[] buffer, int bytes)
    {
        var samples = bytes / 2;
        if (samples == 0)
        {
            return 0;
        }
        double sum = 0;
        for (var i = 0; i < samples; i++)
        {
            double sample = BitConverter.ToInt16(buffer, i * 2);
            sum += sample * sample;
        }
        return (float)(Math.Sqrt(sum / samples) / 32768.0);
    }

    private void BeginRecording(Process process)
    {
        var buffer = new MemoryStream();
        lock (gate)
        {
            recording = buffer;
            dropped = 0;
        }
        microphone = process;

        // The read loop ends by itself when the process is killed
        _ = Task.Run(() =>
        {
            var frame = new byte[FrameBytes];
            var stream = process.StandardOutput.BaseStream;
            try
            {
                while (true)
                {
                    var read = 0;
                    while (read < frame.Length)
                    {
                        var count = stream.Read(frame, read, frame.Length - read);
                        if (count == 0)
                        {
                            return;
                        }
                        read += count;
                    }
                    level = Loudness(frame, frame.Length);
                    lock (gate)
                    {
                        buffer.Write(frame, 0, frame.Length);
                    }
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or InvalidOperationException)
            {
            }
            finally
            {
                level = 0;
            }
        });
    }

    private static Process? StartCapture(string ffmpeg, IEnumerable<string> input, StringBuilder errors)
    {
        var info = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in new[] { "-hide_banner", "-loglevel", "error", "-nostdin" }
            .Concat(input)
            .Concat(new[] { "-ac", "1", "-ar", OpenRouterAudioClient.PcmSampleRate.ToString(), "-f", "s16le", "pipe:1" }))
        {
            info.ArgumentList.Add(argument);
        }

        try
        {
            var process = Process.Start(info);
            if (process == null)
            {
                return null;
            }
            process.ErrorDataReceived += (_, e) =>
            {
                lock (errors)
                {
                    errors.AppendLine(e.Data);
                }
            };
            process.BeginErrorReadLine();
            return process;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    /// <summary>The ffmpeg inputs worth trying for this system, best first.</summary>
    private static IEnumerable<string[]> MicrophoneInputs(string ffmpeg, string? chosen)
    {
        if (OperatingSystem.IsMacOS())
        {
            yield return new[] { "-f", "avfoundation", "-i", ":" + (chosen ?? "0") };
        }
        else if (OperatingSystem.IsWindows())
        {
            var device = chosen ?? FirstWindowsMicrophone(ffmpeg);
            if (device != null)
            {
                yield return new[] { "-f", "dshow", "-i", $"audio={device}" };
            }
        }
        else
        {
            yield return new[] { "-f", "pulse", "-i", chosen ?? "default" }; // PulseAudio and PipeWire
            yield return new[] { "-f", "alsa", "-i", chosen ?? "default" };
        }
    }

    // DirectShow wants the device's name, so ask ffmpeg which ones there are
    private static string? FirstWindowsMicrophone(string ffmpeg)
    {
        var info = new ProcessStartInfo(ffmpeg, "-hide_banner -list_devices true -f dshow -i dummy")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        try
        {
            using var process = Process.Start(info);
            var listing = process?.StandardError.ReadToEndAsync();
            if (process == null || !process.WaitForExit(5000) || listing == null)
            {
                return null;
            }
            return ParseWindowsMicrophone(listing.Result);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    internal static string? ParseWindowsMicrophone(string listing)
    {
        var match = Regex.Match(listing, "\"([^\"]+)\"\\s+\\(audio\\)");
        return match.Success ? match.Groups[1].Value : null;
    }

    private static Process? StartPlayer(string file)
    {
        if (Tools.Find("ffplay") is { } ffplay)
        {
            return Tools.Start(ffplay, new[] { "-nodisp", "-autoexit", "-loglevel", "quiet", "-af", $"adelay={LeadInMilliseconds}:all=1", file });
        }
        return OperatingSystem.IsMacOS() && Tools.Find("afplay") is { } afplay ? Tools.Start(afplay, new[] { file }) : null;
    }

    private static string LastLine(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length == 0 ? "" : lines[^1];
    }
}
