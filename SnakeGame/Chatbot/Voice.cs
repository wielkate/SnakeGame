using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>The microphone and the speakers, plus the OpenRouter calls that turn speech into text and back.</summary>
    internal sealed class Voice : IDisposable
    {
        // Speakers and headsets need a moment to wake up once they are given sound, and the start of the first word is lost
        // to it. This much silence goes in front of every answer, so the word is not.
        private static readonly TimeSpan LeadIn = TimeSpan.FromMilliseconds(1200);

        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        private readonly object gate = new object();
        private MemoryStream recording;
        private WaveInEvent microphone;
        private WaveOutEvent speaker;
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

        /// <summary>Starts recording. Throws when there is no microphone.</summary>
        internal void StartListening()
        {
            var buffer = new MemoryStream();
            var input = new WaveInEvent
            {
                WaveFormat = new WaveFormat(OpenRouterAudioClient.PcmSampleRate, 16, 1),
                BufferMilliseconds = 50,
            };
            input.DataAvailable += (_, e) =>
            {
                level = Loudness(e.Buffer, e.BytesRecorded);
                lock (gate)
                {
                    buffer.Write(e.Buffer, 0, e.BytesRecorded);
                }
            };
            input.StartRecording();
            lock (gate)
            {
                recording = buffer;
                dropped = 0;
            }
            microphone = input;
        }

        /// <summary>Stops recording and returns what was heard as 16 kHz mono PCM.</summary>
        internal byte[] StopListening()
        {
            var input = microphone;
            microphone = null;
            input?.StopRecording();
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

        /// <summary>The root mean square of 16-bit samples, from 0 to 1.</summary>
        private static float Loudness(byte[] buffer, int bytes)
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

        /// <summary>What was said in the recording, or an empty string when nothing could be made out.</summary>
        internal Task<string> Transcribe(byte[] pcm, CancellationToken cancellationToken) =>
            Client().TranscribeAsync(pcm, cancellationToken);

        /// <summary>Reads the text aloud and returns when it has been spoken or <see cref="StopSpeaking"/> was called.</summary>
        /// <param name="started">Called when the sound begins to play, so the screen can follow the voice.</param>
        internal async Task Speak(string text, CancellationToken cancellationToken, Action started = null)
        {
            var mp3 = await Client().SpeakAsync(text, cancellationToken);
            using var reader = new Mp3FileReader(new MemoryStream(mp3));
            using var output = new WaveOutEvent();
            var done = new TaskCompletionSource<bool>();
            output.PlaybackStopped += (_, __) => done.TrySetResult(true);
            output.Init(new SampleToWaveProvider16(new OffsetSampleProvider(reader.ToSampleProvider()) { DelayBy = LeadIn }));
            speaker = output;
            output.Play();
            started?.Invoke();
            using (cancellationToken.Register(() => output.Stop()))
            {
                await done.Task;
            }
            speaker = null;
        }

        internal void StopSpeaking() => speaker?.Stop();

        public void Dispose()
        {
            StopSpeaking();
            StopListening();
        }

        /// <summary>ElevenLabs when ELEVENLABS_API_KEY is set, otherwise OpenRouter.</summary>
        private static ISpeechService Client()
        {
            var eleven = Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY");
            if (!string.IsNullOrWhiteSpace(eleven))
            {
                return new ElevenLabsClient(
                    client,
                    eleven,
                    Setting("ELEVENLABS_STT_MODEL", ElevenLabsClient.DefaultTranscriptionModel),
                    Setting("ELEVENLABS_TTS_MODEL", ElevenLabsClient.DefaultSpeechModel),
                    Setting("ELEVENLABS_VOICE_ID", ElevenLabsClient.DefaultVoice));
            }

            var key = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("Set ELEVENLABS_API_KEY or OPENROUTER_API_KEY for voice.");
            }
            return new OpenRouterAudioClient(client, key);
        }

        private static string Setting(string name, string fallback)
        {
            var value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }
    }
}
