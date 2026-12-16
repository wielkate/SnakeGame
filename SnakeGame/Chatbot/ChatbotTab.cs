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
        private const int LaunchDelayMilliseconds = 1500;
        internal const string Greeting = "Hey there! What's on your mind?";

        private static readonly string[] FruitColors = { YELLOW, BLUE, RED, ORANGE, LILAC, LIME };

        private readonly int width;
        private readonly int height;
        private readonly int left;
        private readonly int top;

        private readonly List<ChatTurn> history = new List<ChatTurn>(); // what the model sees
        private readonly List<(bool FromPlayer, string Text, string Color)> lines = new List<(bool, string, string)>();
        private SettingsDraft draft = new SettingsDraft();
        private string message = string.Empty;
        private readonly object gate = new object(); // the voice screen adds lines from another thread
        private readonly Voice voice = new Voice();
        private readonly VoiceScreen voiceScreen;

        private ChatbotTab()
        {
            voiceScreen = new VoiceScreen(this, voice);
            width = Math.Max(40, Math.Min(84, Console.WindowWidth - 4));
            height = Math.Max(20, Math.Min(28, Console.WindowHeight));
            left = Math.Max(0, (Console.WindowWidth - width) / 2);
            top = Math.Max(0, (Console.WindowHeight - height) / 2);
            lines.Add((false, Greeting, WHITE));
        }

        internal enum Outcome { Leave, Play, Switch }

        internal int Left => left;

        internal int Width => width;

        internal int BoxTop => top + 3;

        internal int ChatHeight => height - 8; // header, progress, message box and hints take the rest

        internal int InputTop => top + 3 + ChatHeight;

        internal int SettledCount => draft.SettledCount;

        internal bool Ready => draft.SettledCount == SettingsDraft.TopicCount;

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

        /// <summary>Typing and voice are two screens. F2 switches between them.</summary>
        private async Task<GameSettings> Run()
        {
            var voiceMode = true; // the chat starts by voice, F2 goes to typing
            while (true)
            {
                var outcome = voiceMode ? await voiceScreen.Run() : await TypeMessages();
                if (outcome == Outcome.Leave)
                {
                    return null;
                }
                if (outcome == Outcome.Play)
                {
                    return draft.ToSettings();
                }
                voiceMode = !voiceMode;
            }
        }

        private async Task<Outcome> TypeMessages()
        {
            DrawHeader();
            DrawChat();
            DrawInput();

            while (true)
            {
                if (!Console.KeyAvailable)
                {
                    await Task.Delay(PollMilliseconds / 4);
                    continue;
                }

                var key = Console.ReadKey(true);
                switch (key.Key)
                {
                    case ConsoleKey.Escape:
                        return Outcome.Leave;
                    case ConsoleKey.F2:
                        return Outcome.Switch;
                    case ConsoleKey.Tab:
                        selectSound.PlaySync();
                        return Outcome.Play;
                    case ConsoleKey.Enter when message.Trim().Length > 0:
                        var wasReady = Ready;
                        if (!await Send())
                        {
                            return Outcome.Leave;
                        }
                        if (Ready && !wasReady)
                        {
                            // Everything is settled: let the answer be read, then start
                            await Task.Delay(LaunchDelayMilliseconds);
                            selectSound.PlaySync();
                            return Outcome.Play;
                        }
                        break;
                    case ConsoleKey.Enter when Ready:
                        selectSound.PlaySync();
                        return Outcome.Play;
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

        /// <summary>Sends the typed message and shows the answer. False when the player left while waiting.</summary>
        private async Task<bool> Send()
        {
            var sent = message.Trim();
            message = string.Empty;
            DrawInput();

            using var cancellation = new CancellationTokenSource();
            var reply = Ask(sent, " Press Enter to retry or Tab to play.", cancellation.Token);
            DrawChat();
            if (!await Wait(reply, cancellation, "thinking"))
            {
                return false;
            }

            if (await reply == null)
            {
                message = sent; // keep it for another try
            }
            DrawHeader();
            DrawChat();
            return true;
        }

        /// <summary>
        /// Adds the message to the chat, asks the AI and adds the answer, which is returned.
        /// Null when it failed, with the reason in the chat, or when it was cancelled.
        /// </summary>
        internal async Task<string> Ask(string sent, string retryHint, CancellationToken cancellationToken)
        {
            AddLine(true, sent, WHITE);
            history.Add(new ChatTurn(true, sent));
            try
            {
                var reply = await AI.Chat(history, draft, cancellationToken);
                history.Add(new ChatTurn(false, reply.Raw));
                draft = draft.Merge(reply.Settings);
                var text = reply.Text;
                if (!Ready && ClaimsReady(text))
                {
                    // The model is wrong about being done: the game knows what is still open
                    text = $"Not quite done yet. Still open: {string.Join(", ", draft.OpenTopics())}.";
                }
                AddLine(false, text, WHITE);
                pickSound.Play();
                return text;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                history.RemoveAt(history.Count - 1);
                RemoveLastLine();
                return null;
            }
            catch (Exception e)
            {
                // The game stays playable without the AI: say why
                history.RemoveAt(history.Count - 1);
                AddLine(false, $"AI setup failed: {e.Message}{retryHint}", YELLOW);
                return null;
            }
        }

        private static bool ClaimsReady(string text) =>
            System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(ready|everything('s| is) set|all set|good to go)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        internal void AddLine(bool fromPlayer, string text, string color)
        {
            lock (gate)
            {
                lines.Add((fromPlayer, text, color));
            }
        }

        private void RemoveLastLine()
        {
            lock (gate)
            {
                lines.RemoveAt(lines.Count - 1);
            }
        }

        /// <summary>The newest message of either side.</summary>
        internal (bool FromPlayer, string Text, string Color) LastLine()
        {
            lock (gate)
            {
                return lines[lines.Count - 1];
            }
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

        public void Dispose()
        {
            voice.Dispose();
        }

        /// <summary>The title, the count and a snake that grows as topics get settled, with one fruit per open topic.</summary>
        internal void DrawHeader()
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
            lock (gate)
            {
                foreach (var (fromPlayer, text, color) in lines)
                {
                    rows.AddRange(Message(fromPlayer, text, color));
                    rows.Add(Blank(inner));
                }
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

        /// <summary>One message as rows. A message longer than <paramref name="maxRows"/> ends with an ellipsis.</summary>
        internal IEnumerable<string> Message(bool fromPlayer, string text, string color, int maxRows = int.MaxValue)
        {
            var textWidth = width - 4 - LabelWidth;
            var label = fromPlayer ? "You" : "Snake";
            var wrapped = Wrap(text, textWidth).ToList();
            if (wrapped.Count > maxRows)
            {
                wrapped = wrapped.Take(maxRows).ToList();
                wrapped[maxRows - 1] = Cut(wrapped[maxRows - 1], textWidth - 1) + "…";
            }
            foreach (var line in wrapped)
            {
                yield return Text(" " + label.PadRight(LabelWidth), fromPlayer ? BROWN : GREEN)
                    + Text(line.PadRight(textWidth) + " ", color);
                label = string.Empty;
            }
        }

        internal IEnumerable<string> Chips()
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
            var body = message.Length == 0
                ? Field("█", WHITE) + Field(Cut(placeholder, space).PadRight(space), STONE)
                : Field(typed, WHITE) + Field("█".PadRight(space - typed.Length + 1), WHITE);

            Write(left, InputTop, Text("╭" + new string('─', inner) + "╮", GREEN));
            Write(left, InputTop + 1, Text("│", GREEN) + Field(" > ", GREEN) + body + Field(" ", WHITE) + Text("│", GREEN));
            Write(left, InputTop + 2, Text("╰" + new string('─', inner) + "╯", GREEN));

            var enter = message.Trim().Length == 0 && Ready ? "play" : "send";
            DrawHints(("Enter", enter), ("F2", "voice mode"), ("Tab", "play now"), ("Esc", "back"));
        }

        /// <summary>The keys that work on this screen, under the input box.</summary>
        /// <returns>How many columns the hints take, including the space after the last one.</returns>
        internal int DrawHints(params (string Key, string Action)[] hints)
        {
            var row = string.Empty;
            var used = 0;
            foreach (var (key, action) in hints)
            {
                row += Text(key, RAIN_HEAD) + Text(" " + action + "   ", GREY);
                used += key.Length + action.Length + 4;
            }
            Write(left, InputTop + 4, row + Blank(width - used));
            return used;
        }

        internal static IEnumerable<string> Wrap(string text, int width)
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

        internal static string Cut(string text, int width) => text.Length > width ? text.Substring(0, width) : text;

        internal static string Blank(int length) => Text(new string(' ', Math.Max(0, length)), GREY);

        internal static string Text(string text, string color) => text.Pastel(color).PastelBg(BACKGROUND_GREEN);

        internal static string Field(string text, string color) => text.Pastel(color).PastelBg(BAR_EMPTY);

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

        internal static void Write(int column, int row, string text)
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
