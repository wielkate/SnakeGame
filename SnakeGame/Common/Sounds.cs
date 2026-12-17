using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SnakeGame;

/// <summary>
/// Sound effects. Windows plays them itself; macOS and Linux hand them to the system's player.
/// Without one, or with sound turned off, nothing is played and nothing goes wrong.
/// </summary>
internal static class Sounds
{
    private static bool enabled = true;

    internal static void Enable(bool on) => enabled = on;

    // Next to the executable, so the game can be started from any folder
    private static string PathOf(string file) => Path.Combine(AppContext.BaseDirectory, "Sounds", file);

    internal static readonly SoundClip countdownSound = new("countdown.wav");
    internal static readonly SoundClip gameOverSound = new("game_over.wav");
    internal static readonly SoundClip introSound = new("intro.wav");
    internal static readonly SoundClip pickSound = new("pick.wav");
    internal static readonly SoundClip selectSound = new("select.wav");

    /// <summary>How long a WAV file plays, read from its header. Three seconds when it cannot be read.</summary>
    internal static TimeSpan Length(string file)
    {
        try
        {
            using var reader = new BinaryReader(File.OpenRead(PathOf(file)));
            reader.ReadBytes(12); // RIFF, size, WAVE
            var byteRate = 0;
            while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
            {
                var id = new string(reader.ReadChars(4));
                var size = reader.ReadInt32();
                if (id == "fmt ")
                {
                    reader.ReadBytes(8);
                    byteRate = reader.ReadInt32();
                    reader.ReadBytes(size - 12);
                }
                else if (id == "data")
                {
                    return byteRate > 0 ? TimeSpan.FromSeconds((double)size / byteRate) : TimeSpan.FromSeconds(3);
                }
                else
                {
                    reader.ReadBytes(size + (size & 1));
                }
            }
        }
        catch (Exception e) when (e is IOException or EndOfStreamException or UnauthorizedAccessException)
        {
        }
        return TimeSpan.FromSeconds(3);
    }

    internal sealed class SoundClip
    {
        private static readonly Lazy<(string Program, string[] Arguments)?> UnixPlayer = new(FindUnixPlayer);

        private readonly string file;
        private Process? playing;

        internal SoundClip(string file) => this.file = file;

        internal void Play() => Start(wait: false);

        internal void PlaySync() => Start(wait: true);

        internal void Stop()
        {
            if (OperatingSystem.IsWindows())
            {
                Windows.PlaySound(null, IntPtr.Zero, 0);
                return;
            }
            Tools.Kill(playing);
            playing = null;
        }

        private void Start(bool wait)
        {
            if (!enabled || !File.Exists(PathOf(file)))
            {
                return;
            }

            if (OperatingSystem.IsWindows())
            {
                Windows.PlaySound(PathOf(file), IntPtr.Zero, Windows.Filename | Windows.NoDefault | (wait ? Windows.Sync : Windows.Async));
                return;
            }

            if (UnixPlayer.Value is not { } player)
            {
                return;
            }
            Stop();
            playing = Tools.Start(player.Program, player.Arguments.Append(PathOf(file)));
            if (wait && playing != null)
            {
                playing.WaitForExit();
            }
        }

        private static (string Program, string[] Arguments)? FindUnixPlayer()
        {
            var candidates = new (string Name, string[] Arguments)[]
            {
                ("afplay", Array.Empty<string>()), // macOS
                ("paplay", Array.Empty<string>()), // PulseAudio and PipeWire
                ("aplay", new[] { "-q" }),
                ("ffplay", new[] { "-nodisp", "-autoexit", "-loglevel", "quiet" }),
            };
            foreach (var (name, arguments) in candidates)
            {
                if (Tools.Find(name) is { } path)
                {
                    return (path, arguments);
                }
            }
            return null;
        }
    }

    private static class Windows
    {
        internal const uint Sync = 0x0000;
        internal const uint Async = 0x0001;
        internal const uint NoDefault = 0x0002;
        internal const uint Filename = 0x00020000;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        internal static extern bool PlaySound(string? sound, IntPtr module, uint flags);
    }
}
