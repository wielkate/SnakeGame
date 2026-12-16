using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>The microphone and the speakers, plus the OpenRouter calls that turn speech into text and back.</summary>
    internal sealed class Voice : IDisposable
    {
        private static readonly HttpClient client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        private readonly object gate = new object();
        private MemoryStream recording;
        private WaveInEvent microphone;
        private WaveOutEvent speaker;

        internal bool Listening => microphone != null;

        /// <summary>Starts recording. Throws when there is no microphone.</summary>
        internal void StartListening()
        {
            var buffer = new MemoryStream();
            var input = new WaveInEvent { WaveFormat = new WaveFormat(OpenRouterAudioClient.PcmSampleRate, 16, 1) };
            input.DataAvailable += (_, e) =>
            {
                lock (gate)
                {
                    buffer.Write(e.Buffer, 0, e.BytesRecorded);
                }
            };
            input.StartRecording();
            recording = buffer;
            microphone = input;
        }

        /// <summary>Stops recording and returns what was heard as 16 kHz mono PCM.</summary>
        internal byte[] StopListening()
        {
            var input = microphone;
            microphone = null;
            input?.StopRecording();
            input?.Dispose();
            lock (gate)
            {
                var pcm = recording?.ToArray() ?? Array.Empty<byte>();
                recording = null;
                return pcm;
            }
        }

        /// <summary>What was said in the recording, or an empty string when nothing could be made out.</summary>
        internal Task<string> Transcribe(byte[] pcm, CancellationToken cancellationToken) =>
            Client().TranscribeAsync(pcm, cancellationToken);

        /// <summary>Reads the text aloud and returns when it has been spoken or <see cref="StopSpeaking"/> was called.</summary>
        internal async Task Speak(string text, CancellationToken cancellationToken)
        {
            var mp3 = await Client().SpeakAsync(text, cancellationToken);
            using var reader = new Mp3FileReader(new MemoryStream(mp3));
            using var output = new WaveOutEvent();
            var done = new TaskCompletionSource<bool>();
            output.PlaybackStopped += (_, __) => done.TrySetResult(true);
            output.Init(reader);
            speaker = output;
            output.Play();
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
