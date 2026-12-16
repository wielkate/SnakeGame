using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;
using static SnakeGame.ChatbotTab;

namespace SnakeGame
{
    /// <summary>
    /// The chat by voice. Bars move like a recording while Snake speaks and rest as one line while the player speaks,
    /// and only the newest text is shown under them. The microphone is always open: speech is found by its level.
    /// </summary>
    internal sealed class VoiceScreen
    {
        private const int FrameMilliseconds = 50;
        private const int MaxLength = 300;
        private const int TextRows = 4;
        private const double PrerollSeconds = 0.4; // kept from before the first loud moment, so no first word is lost
        private const double MinSpeechSeconds = 0.3;
        private const double Smoothing = 0.3;

        private static readonly int[,] Dots = { { 0x01, 0x02, 0x04, 0x40 }, { 0x08, 0x10, 0x20, 0x80 } }; // braille bits of a 2x4 cell

        private enum Phase { Listening, Hearing, Thinking, Speaking }

        private readonly ChatbotTab tab;
        private readonly Voice voice;
        private readonly SpeechDetector detector = new SpeechDetector();
        private readonly int prerollBytes = (int)(OpenRouterAudioClient.PcmSampleRate * 2 * PrerollSeconds);

        private volatile Phase phase = Phase.Listening;
        private volatile bool launch; // the last answer settled the last topic
        private CancellationTokenSource turn;
        private Task turnTask = Task.CompletedTask;
        private long speechStart;
        private bool greeted; // the first line is read aloud once, not on every return to this screen
        private double amplitude;
        private int waveRows = 3;
        private (string Text, int Settled, Phase Phase, int Dots)? drawn;

        internal VoiceScreen(ChatbotTab tab, Voice voice)
        {
            this.tab = tab;
            this.voice = voice;
        }

        private int Space => tab.ChatHeight - 2;

        /// <summary>Listens and answers until the player switches screen, starts the game or goes back.</summary>
        internal async Task<Outcome> Run()
        {
            try
            {
                voice.StartListening();
            }
            catch (Exception e)
            {
                // The typing screen shows the reason
                tab.AddLine(false, $"Microphone failed: {e.Message}", YELLOW);
                return Outcome.Switch;
            }

            phase = Phase.Listening;
            launch = false;
            detector.Reset();
            amplitude = 0;
            drawn = null;
            if (!greeted && tab.LastLine().Text == Greeting)
            {
                greeted = true;
                phase = Phase.Speaking;
                turn = new CancellationTokenSource();
                turnTask = Say(Greeting, turn.Token);
            }
            var clock = Stopwatch.StartNew();
            try
            {
                while (true)
                {
                    while (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true);
                        if (key.Key == ConsoleKey.Escape)
                        {
                            return Outcome.Leave;
                        }
                        if (key.Key == ConsoleKey.Tab)
                        {
                            selectSound.PlaySync();
                            return Outcome.Play;
                        }
                        if (key.Key == ConsoleKey.F2)
                        {
                            return Outcome.Switch;
                        }
                    }

                    var seconds = clock.Elapsed.TotalSeconds;
                    Listen(seconds);
                    if (launch && phase == Phase.Listening)
                    {
                        // The answer has been read aloud, so the game can start
                        selectSound.PlaySync();
                        return Outcome.Play;
                    }
                    Draw(seconds);
                    await Task.Delay(FrameMilliseconds);
                }
            }
            finally
            {
                await Stop();
            }
        }

        /// <summary>Follows the microphone: waits for speech, cuts out what was said and hands it to <see cref="Respond"/>.</summary>
        private void Listen(double seconds)
        {
            switch (phase)
            {
                case Phase.Listening:
                case Phase.Hearing:
                    switch (detector.Feed(voice.Level, seconds))
                    {
                        case SpeechEvent.Started:
                            phase = Phase.Hearing;
                            speechStart = Math.Max(0, voice.Position - prerollBytes);
                            break;
                        case SpeechEvent.Ended:
                            Answer();
                            break;
                        default:
                            if (phase == Phase.Listening)
                            {
                                voice.Forget(voice.Position - prerollBytes); // only the last moment of silence is worth keeping
                            }
                            break;
                    }
                    break;
                default:
                    if (turnTask.IsCompleted)
                    {
                        // What the microphone picked up meanwhile is Snake's own voice
                        voice.Forget(voice.Position);
                        detector.Reset();
                        phase = Phase.Listening;
                    }
                    break;
            }
        }

        private void Answer()
        {
            var pcm = voice.Since(speechStart);
            voice.Forget(voice.Position);
            if (detector.Duration < MinSpeechSeconds)
            {
                phase = Phase.Listening; // a click or a cough
                return;
            }

            phase = Phase.Thinking;
            turn?.Dispose();
            turn = new CancellationTokenSource();
            turnTask = Respond(pcm, turn.Token);
        }

        /// <summary>Turns speech into text, asks the AI and reads the answer aloud.</summary>
        private async Task Respond(byte[] pcm, CancellationToken cancellationToken)
        {
            string heard;
            try
            {
                heard = await voice.Transcribe(pcm, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                tab.AddLine(false, $"Voice failed: {e.Message} Speak again or press F2 to type.", YELLOW);
                return;
            }

            if (heard.Length == 0)
            {
                tab.AddLine(false, "I could not make that out. Say it again.", YELLOW);
                return;
            }

            var wasReady = tab.Ready;
            var reply = await tab.Ask(heard.Length > MaxLength ? heard.Substring(0, MaxLength) : heard,
                " Say it again or press Tab to play.", cancellationToken);
            if (reply == null)
            {
                return;
            }

            launch = tab.Ready && !wasReady;
            phase = Phase.Speaking;
            await Say(reply, cancellationToken);
        }

        /// <summary>Reads the text aloud. It is already on screen, so a failure here is not worth showing.</summary>
        private async Task Say(string text, CancellationToken cancellationToken)
        {
            try
            {
                await voice.Speak(text, cancellationToken);
            }
            catch (Exception)
            {
            }
        }

        private async Task Stop()
        {
            turn?.Cancel();
            try
            {
                await turnTask;
            }
            catch (Exception)
            {
            }
            voice.StopSpeaking();
            voice.StopListening();
            turn?.Dispose();
            turn = null;
            turnTask = Task.CompletedTask;
        }

        private void Draw(double seconds)
        {
            var target = phase == Phase.Speaking ? VoiceWaves.Loudness(seconds) : 0; // one resting line otherwise
            amplitude += (target - amplitude) * Smoothing;
            if (amplitude < 0.01 && target == 0)
            {
                amplitude = 0;
            }

            var last = tab.LastLine();
            var dots = phase == Phase.Thinking ? (int)(seconds * 3) % 3 + 1 : 0;
            var now = (last.Text, tab.SettledCount, phase, dots);
            if (drawn != now)
            {
                drawn = now;
                tab.DrawHeader();
                DrawDetails(last);
                DrawStatus(dots);
            }
            DrawWaves(seconds);
        }

        /// <summary>The moving bars, redrawn on every frame.</summary>
        private void DrawWaves(double seconds)
        {
            var inner = tab.Width - 2;
            var y = tab.BoxTop + 1;
            foreach (var row in Waves(inner, waveRows, seconds, amplitude))
            {
                Write(tab.Left, y++, Text("│", PLATE_BORDER) + row + Text("│", PLATE_BORDER));
            }
        }

        /// <summary>The box around the bars, the newest text under them and the chips, redrawn when something changed.</summary>
        private void DrawDetails((bool FromPlayer, string Text, string Color) last)
        {
            var inner = tab.Width - 2;
            var chips = tab.Chips().ToList();
            waveRows = Math.Max(3, Space - 1 - TextRows - 1 - chips.Count);

            var rows = new List<string>();
            rows.Add(Blank(inner));
            var text = tab.Message(last.FromPlayer, last.Text, last.Color, TextRows).ToList();
            rows.AddRange(text);
            for (var i = text.Count; i < TextRows; i++)
            {
                rows.Add(Blank(inner));
            }
            rows.Add(Blank(inner));
            rows.AddRange(chips);

            var y = tab.BoxTop;
            Write(tab.Left, y, Text("╭" + new string('─', inner) + "╮", PLATE_BORDER));
            var first = y + 1 + waveRows;
            for (var i = 0; first + i < y + tab.ChatHeight - 1; i++)
            {
                var row = i < rows.Count ? rows[i] : Blank(inner);
                Write(tab.Left, first + i, Text("│", PLATE_BORDER) + row + Text("│", PLATE_BORDER));
            }
            Write(tab.Left, y + tab.ChatHeight - 1, Text("╰" + new string('─', inner) + "╯", PLATE_BORDER));
        }

        /// <summary>The box where the typing screen has the message field, and the keys.</summary>
        private void DrawStatus(int dots)
        {
            var inner = tab.Width - 2;
            var space = inner - 5;
            string mark;
            string markColor;
            string status;
            string statusColor;
            switch (phase)
            {
                case Phase.Hearing:
                    (mark, markColor, status, statusColor) = ("● ", RED, "Hearing you...", RED);
                    break;
                case Phase.Thinking:
                    (mark, markColor, status, statusColor) = ("● ", GREY, "Thinking" + new string('.', dots), GREY);
                    break;
                case Phase.Speaking:
                    (mark, markColor, status, statusColor) = ("● ", GREEN, "Snake is speaking", GREEN);
                    break;
                default:
                    (mark, markColor, status, statusColor) = ("● ", LIME, "Listening... just speak", STONE);
                    break;
            }

            var y = tab.InputTop;
            Write(tab.Left, y, Text("╭" + new string('─', inner) + "╮", GREEN));
            Write(tab.Left, y + 1, Text("│", GREEN) + Field(" ", WHITE) + Field(mark, markColor)
                + Field(Cut(status, space).PadRight(space), statusColor) + Field(" ", WHITE) + Text("│", GREEN));
            Write(tab.Left, y + 2, Text("╰" + new string('─', inner) + "╯", GREEN));
            tab.DrawHints(("F2", "typing mode"), ("Tab", "play now"), ("Esc", "back"));
        }

        /// <summary>
        /// The bars as rows of braille characters, two dots wide and four high each, so they are thin and smooth.
        /// Every bar grows up and down from the middle line and is brightest there. At zero amplitude only the line is left.
        /// </summary>
        private static IEnumerable<string> Waves(int columns, int rows, double seconds, double amplitude)
        {
            var pixelsWide = columns * 2;
            var pixelsHigh = rows * 4;
            var middle = (pixelsHigh - 1) / 2.0;
            var bits = new int[rows, columns];

            for (var px = 0; px < pixelsWide; px++)
            {
                var half = VoiceWaves.Bar(px, pixelsWide, seconds) * amplitude * middle;
                var from = Math.Clamp((int)Math.Floor(middle - half), 0, pixelsHigh - 1);
                var to = Math.Clamp((int)Math.Ceiling(middle + half), 0, pixelsHigh - 1);
                for (var py = from; py <= to; py++)
                {
                    bits[py / 4, px / 2] |= Dots[px % 2, py % 4];
                }
            }

            for (var row = 0; row < rows; row++)
            {
                var distance = Math.Abs(row * 4 + 1.5 - middle) / middle;
                var color = distance < 0.3 ? RAIN_HEAD : distance < 0.65 ? GREEN : RAIN_MID;
                var line = new StringBuilder();
                for (var column = 0; column < columns; column++)
                {
                    line.Append(bits[row, column] == 0 ? ' ' : (char)(0x2800 + bits[row, column]));
                }
                yield return Text(line.ToString(), color);
            }
        }
    }
}
