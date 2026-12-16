using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Pastel;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    /// <summary>A chat that settles the settings message by message, with what is already set shown as chips.</summary>
    internal class ChatbotTab : IDisposable
    {
        private const int MaxLength = 300;
        private const int LabelWidth = 8;
        private const int PollMilliseconds = 100;
        private const int MinVoiceBytes = OpenRouterAudioClient.PcmSampleRate * 2 * 3 / 10; // 0.3 s of 16-bit audio
        private const string Greeting = "Hey there! What's on your mind?";

        private static readonly string[] FruitColors = { YELLOW, BLUE, RED, ORANGE, LILAC, LIME };

        private readonly int width;
        private readonly int height;
        private readonly int left;
        private readonly int top;

        private readonly List<ChatTurn> history = new List<ChatTurn>(); // what the model sees
        private readonly List<(bool FromPlayer, string Text, string Color)> lines = new List<(bool, string, string)>();
        private SettingsDraft draft = new SettingsDraft();
        private string message = string.Empty;
        private readonly Voice voice = new Voice();
        private CancellationTokenSource speech; // reading the last answer aloud

        private ChatbotTab()
        {
            width = Math.Max(40, Math.Min(84, Console.WindowWidth - 4));
            height = Math.Max(20, Math.Min(28, Console.WindowHeight));
            left = Math.Max(0, (Console.WindowWidth - width) / 2);
            top = Math.Max(0, (Console.WindowHeight - height) / 2);
            lines.Add((false, Greeting, WHITE));
        }

        private int ChatHeight => height - 8; // header, progress, message box and hints take the rest

        private int InputTop => top + 3 + ChatHeight;

        private bool Ready => draft.SettledCount == SettingsDraft.TopicCount;

        /// <summary>Returns the settings to play with, or null when the player goes back to the menu.</summary>
        internal static async Task<GameSettings> TabAsync()
        {
            Console.CursorVisible = false;
            ClearScreen();
            using var tab = new ChatbotTab();
            var settings = await tab.Run();
            ClearScreen();
            return settings;
        }

        private async Task<GameSettings> Run()
        {
            DrawHeader();
            DrawChat();
            DrawInput();

            while (true)
            {
                var key = Console.ReadKey(true);
                switch (key.Key)
                {
                    case ConsoleKey.Escape:
                        return null;
                    case ConsoleKey.F2:
                        if (!await ToggleMicrophone())
                        {
                            return null;
                        }
                        break;
                    case ConsoleKey.Tab:
                        selectSound.PlaySync();
                        return draft.ToSettings();
                    case ConsoleKey.Enter when message.Trim().Length > 0:
                        if (!await Send())
                        {
                            return null;
                        }
                        break;
                    case ConsoleKey.Enter when Ready:
                        selectSound.PlaySync();
                        return draft.ToSettings();
                    case ConsoleKey.Backspace when message.Length > 0:
                        message = message.Remove(message.Length - 1);
                        break;
                    default:
                        if (!char.IsControl(key.KeyChar) && message.Length < MaxLength)
                        {
                            message += key.KeyChar;
                        }
                        break;
                }
                DrawInput();
            }
        }

        /// <summary>Sends the message and shows the answer. False when the player left while waiting.</summary>
        private async Task<bool> Send(bool spoken = false)
        {
            var sent = message.Trim();
            message = string.Empty;
            lines.Add((true, sent, WHITE));
            history.Add(new ChatTurn(true, sent));
            DrawInput();

            using var cancellation = new CancellationTokenSource();
            try
            {
                var request = AI.Chat(history, cancellation.Token);
                if (!await Wait(request, cancellation, "thinking"))
                {
                    return false;
                }

                var reply = await request;
                history.Add(new ChatTurn(false, reply.Raw));
                lines.Add((false, reply.Text, WHITE));
                draft = draft.Merge(reply.Settings);
                pickSound.Play();
                if (spoken)
                {
                    speech = new CancellationTokenSource();
                    _ = SpeakQuietly(reply.Text, speech.Token);
                }
            }
            catch (Exception e)
            {
                // The game stays playable without the AI: say why, and keep the message for another try
                history.RemoveAt(history.Count - 1);
                lines.Add((false, $"AI setup failed: {e.Message} Press Enter to retry or Tab to play.", YELLOW));
                message = sent;
            }

            DrawHeader();
            DrawChat();
            return true;
        }

        /// <summary>Shows an animated label until the task is done. False when the player pressed Esc to leave.</summary>
        private async Task<bool> Wait(Task task, CancellationTokenSource cancellation, string label)
        {
            for (var dots = 0; !task.IsCompleted; dots++)
            {
                DrawChat(label + new string('.', (dots / 3 % 3) + 1));
                while (Console.KeyAvailable)
                {
                    if (Console.ReadKey(true).Key == ConsoleKey.Escape)
                    {
                        cancellation.Cancel();
                        return false;
                    }
                }
                await Task.WhenAny(task, Task.Delay(PollMilliseconds));
            }
            return true;
        }

        /// <summary>
        /// The first press opens the microphone, the second closes it and sends what was said.
        /// False when the player left while waiting.
        /// </summary>
        private async Task<bool> ToggleMicrophone()
        {
            speech?.Cancel();
            if (!voice.Listening)
            {
                try
                {
                    voice.StartListening();
                }
                catch (Exception e)
                {
                    lines.Add((false, $"Microphone failed: {e.Message}", YELLOW));
                    DrawChat();
                }
                return true;
            }

            var recording = voice.StopListening();
            DrawInput();
            if (recording.Length < MinVoiceBytes)
            {
                lines.Add((false, "I did not hear anything. Press F2 and speak.", YELLOW));
                DrawChat();
                return true;
            }

            using var cancellation = new CancellationTokenSource();
            string heard;
            try
            {
                var transcript = voice.Transcribe(recording, cancellation.Token);
                if (!await Wait(transcript, cancellation, "listening"))
                {
                    return false;
                }
                heard = await transcript;
            }
            catch (Exception e)
            {
                lines.Add((false, $"Voice failed: {e.Message} Press F2 to try again or type instead.", YELLOW));
                DrawChat();
                return true;
            }

            if (heard.Length == 0)
            {
                lines.Add((false, "I could not make that out. Press F2 and try again.", YELLOW));
                DrawChat();
                return true;
            }

            message = heard.Length > MaxLength ? heard.Substring(0, MaxLength) : heard;
            return await Send(spoken: true);
        }

        /// <summary>Reads the answer aloud. The text is already on screen, so a failure here is not worth showing.</summary>
        private async Task SpeakQuietly(string text, CancellationToken cancellationToken)
        {
            try
            {
                await voice.Speak(text, cancellationToken);
            }
            catch (Exception)
            {
            }
        }

        public void Dispose()
        {
            speech?.Cancel();
            voice.Dispose();
        }

        /// <summary>The title, the count and a snake that grows as topics get settled, with one fruit per open topic.</summary>
        private void DrawHeader()
        {
            var count = $"{draft.SettledCount} of {SettingsDraft.TopicCount} set";
            Write(left, top, Text("SNAKE", RAIN_HEAD) + Text("  AI setup", BROWN)
                + Text(count.PadLeft(width - 15), GREY));

            var segments = Math.Max(1, draft.SettledCount * 2);
            var track = Text(string.Concat(Enumerable.Repeat("█▉", segments - 1)), GREEN) + Text("█▉", RAIN_HEAD);
            var used = segments * 2;
            for (var i = 0; i < SettingsDraft.TopicCount - draft.SettledCount; i++)
            {
                track += Text("   ", GREY) + Text("●", FruitColors[i]);
                used += 4;
            }
            Write(left, top + 2, track + Text(new string(' ', Math.Max(0, width - used)), GREY));
        }

        /// <summary>The newest messages that fit, then the chips.</summary>
        private void DrawChat(string waiting = null)
        {
            var inner = width - 2;
            var rows = new List<string>();
            foreach (var (fromPlayer, text, color) in lines)
            {
                rows.AddRange(Message(fromPlayer, text, color));
                rows.Add(Blank(inner));
            }
            if (waiting != null)
            {
                rows.AddRange(Message(false, waiting, GREY));
                rows.Add(Blank(inner));
            }
            rows.AddRange(Chips());

            var space = ChatHeight - 2;
            var visible = rows.Skip(Math.Max(0, rows.Count - space)).ToList();
            var y = top + 3;
            Write(left, y, Text("╭" + new string('─', inner) + "╮", PLATE_BORDER));
            for (var i = 0; i < space; i++)
            {
                var row = i < visible.Count ? visible[i] : Blank(inner);
                Write(left, y + 1 + i, Text("│", PLATE_BORDER) + row + Text("│", PLATE_BORDER));
            }
            Write(left, y + ChatHeight - 1, Text("╰" + new string('─', inner) + "╯", PLATE_BORDER));
        }

        private IEnumerable<string> Message(bool fromPlayer, string text, string color)
        {
            var textWidth = width - 4 - LabelWidth;
            var label = fromPlayer ? "You" : "Snake";
            foreach (var line in Wrap(text, textWidth))
            {
                yield return Text(" " + label.PadRight(LabelWidth), fromPlayer ? BROWN : GREEN)
                    + Text(line.PadRight(textWidth) + " ", color);
                label = string.Empty;
            }
        }

        private IEnumerable<string> Chips()
        {
            var settings = draft.ToSettings();
            var chips = new (bool Set, string Value, string Open)[]
            {
                (draft.Speed.HasValue, settings.Speed.ToString(), "Speed?"),
                (draft.SnakeColor.HasValue, settings.SnakeColor.ToString(), "Snake?"),
                (draft.BoardColor.HasValue, settings.BoardColor.ToString(), "Board?"),
                (draft.FruitsNumber.HasValue, $"{settings.FruitsNumber} fruit", "Fruit?"),
                (draft.BoardHeight.HasValue || draft.BoardWidth.HasValue, $"{settings.BoardWidth}×{settings.BoardHeight}", "Size?"),
                (draft.ObstaclesNumber.HasValue, $"{settings.ObstaclesNumber} obstacles", "Obstacles?"),
            };

            var inner = width - 2;
            var rows = new[] { "", "", "" };
            var used = 0;
            foreach (var (set, value, open) in chips)
            {
                var label = $" {(set ? value : open)} ";
                if (used > 0 && used + label.Length + 4 > inner)
                {
                    foreach (var row in rows) yield return row + Blank(inner - used);
                    rows = new[] { "", "", "" };
                    used = 0;
                }
                var border = set ? GREEN : PLATE_BORDER;
                var horizontal = new string('─', label.Length);
                rows[0] += Text(" ╭" + horizontal + "╮", border);
                rows[1] += Text(" │", border) + Text(label, set ? WHITE : STONE) + Text("│", border);
                rows[2] += Text(" ╰" + horizontal + "╯", border);
                used += label.Length + 3;
            }
            foreach (var row in rows) yield return row + Blank(inner - used);
        }

        private void DrawInput()
        {
            var inner = width - 2;
            var space = inner - 5; // " > " before the text, the cursor and a margin after it
            var placeholder = Ready ? "Press Enter to play, or ask for a change" : "Describe your game...";
            var typed = message.Length > space ? message.Substring(message.Length - space) : message;
            var body = voice.Listening
                ? Field("● ", RED) + Field(Cut("Listening... press F2 to send", space).PadRight(space), RED)
                : message.Length == 0
                ? Field("█", WHITE) + Field(Cut(placeholder, space).PadRight(space), STONE)
                : Field(typed, WHITE) + Field("█".PadRight(space - typed.Length + 1), WHITE);

            Write(left, InputTop, Text("╭" + new string('─', inner) + "╮", GREEN));
            Write(left, InputTop + 1, Text("│", GREEN) + Field(" > ", GREEN) + body + Field(" ", WHITE) + Text("│", GREEN));
            Write(left, InputTop + 2, Text("╰" + new string('─', inner) + "╯", GREEN));

            var enter = message.Trim().Length == 0 && Ready ? " play   " : " send   ";
            var microphone = voice.Listening ? " send voice   " : " speak   ";
            Write(left, InputTop + 4,
                Text("Enter", RAIN_HEAD) + Text(enter, GREY) +
                Text("F2", RAIN_HEAD) + Text(microphone, GREY) +
                Text("Tab", RAIN_HEAD) + Text(" defaults   ", GREY) +
                Text("Esc", RAIN_HEAD) + Text(" back", GREY));
        }

        private static IEnumerable<string> Wrap(string text, int width)
        {
            while (text.Length > width)
            {
                var cut = text.LastIndexOf(' ', width);
                cut = cut > 0 ? cut : width; // a word longer than the line is split
                yield return text.Substring(0, cut);
                text = text.Substring(cut).TrimStart();
            }
            yield return text;
        }

        private static string Cut(string text, int width) => text.Length > width ? text.Substring(0, width) : text;

        private static string Blank(int length) => Text(new string(' ', Math.Max(0, length)), GREY);

        private static string Text(string text, string color) => text.Pastel(color).PastelBg(BACKGROUND_GREEN);

        private static string Field(string text, string color) => text.Pastel(color).PastelBg(BAR_EMPTY);

        private static void ClearScreen()
        {
            Console.SetCursorPosition(0, 0);
            var empty = Blank(Console.WindowWidth);
            for (var row = 0; row < Console.WindowHeight - 1; row++)
            {
                Console.WriteLine(empty);
            }
            Console.SetCursorPosition(0, 0);
        }

        private static void Write(int column, int row, string text)
        {
            // A window that is too small cuts the screen off instead of crashing
            if (column < Console.BufferWidth && row < Console.BufferHeight)
            {
                Console.SetCursorPosition(column, row);
                Console.Write(text);
            }
        }
    }
}
