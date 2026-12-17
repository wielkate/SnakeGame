#nullable disable
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SnakeGame.Core;

namespace SnakeGame
{
    /// <summary>
    /// Welcomes the player by voice once the intro sound is over, asks how to set the game up and listens for the answer.
    /// It gives up quietly when voice is not available (no key, no microphone), so the keys always work.
    /// </summary>
    internal static class MenuVoice
    {
        internal const string Welcome = "Welcome to the Snake Game! How would you like to set it up: manually, with AI by typing, or with AI by voice?";
        private const string Again = "Sorry, I did not catch that. Manually, AI by typing, or AI by voice?";

        private const int Rounds = 3;
        private const double WaitForSpeechSeconds = 12;
        private const double MinSpeechSeconds = 0.25;
        private const double PrerollSeconds = 0.4;
        private const int FrameMilliseconds = 40;
        private const int EchoMilliseconds = 300; // the room still rings for a moment after Snake has spoken

        /// <param name="speaking">Called when Snake starts to speak.</param>
        /// <summary>The way the player asked for, or null when voice failed, was cancelled or was not understood.</summary>
        internal static async Task<SetupAnswer?> Run(Voice voice, TimeSpan introLength, Action speaking, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(introLength, cancellationToken);
                var question = Welcome;
                for (var round = 0; round < Rounds; round++)
                {
                    await voice.Speak(question, cancellationToken, speaking);
                    await Task.Delay(EchoMilliseconds, cancellationToken);

                    var heard = await Listen(voice, cancellationToken);
                    if (heard != null)
                    {
                        var answer = SetupAnswers.Parse(await voice.Transcribe(heard, cancellationToken));
                        if (answer != SetupAnswer.Unclear)
                        {
                            return answer;
                        }
                    }
                    question = Again;
                }
            }
            catch (Exception)
            {
                // Cancelled by a key, or voice is not set up: the menu goes on without it
            }
            finally
            {
                voice.StopSpeaking();
                voice.StopListening();
            }
            return null;
        }

        /// <summary>Records one utterance. Null when nobody spoke in time, or it was only a click.</summary>
        private static async Task<byte[]> Listen(Voice voice, CancellationToken cancellationToken)
        {
            var detector = new SpeechDetector();
            var preroll = (int)(OpenRouterAudioClient.PcmSampleRate * 2 * PrerollSeconds);
            var clock = Stopwatch.StartNew();
            long start = 0;

            voice.StartListening();
            try
            {
                while (clock.Elapsed.TotalSeconds < WaitForSpeechSeconds || detector.Speaking)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    switch (detector.Feed(voice.Level, clock.Elapsed.TotalSeconds))
                    {
                        case SpeechEvent.Started:
                            start = Math.Max(0, voice.Position - preroll);
                            break;
                        case SpeechEvent.Ended:
                            return detector.Duration < MinSpeechSeconds ? null : voice.Since(start);
                        default:
                            if (!detector.Speaking)
                            {
                                voice.Forget(voice.Position - preroll);
                            }
                            break;
                    }
                    await Task.Delay(FrameMilliseconds, cancellationToken);
                }
                return null;
            }
            finally
            {
                voice.StopListening();
            }
        }
    }
}
