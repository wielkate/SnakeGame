using System;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Pastel;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Enum;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    internal class Menu
    {
        private const int RainFrameMilliseconds = 25;
        private const int CursorBlinkFrames = 10;
        private const int PlatePadding = 6;

        private static readonly SetupMode[] modes = { SetupMode.Manual, SetupMode.AiText, SetupMode.AiVoice };

        private const string Fact = "Nokia made Snake famous by preloading it on the Nokia 6110 in 1997.";

        private static int selectedIndex = 0;
        private static volatile bool snakeSpeaks; // the options appear when Snake starts to speak
        private static int menuTopPosition;
        private static Rectangle plate;

        internal static async Task Display()
        {
            SetupConsole();
            LoadSounds();
            introSound.Play();
            await MainTab();
        }

        /// <summary>The menu comes once. After that Esc goes round the three setups: manual, AI by typing, AI by voice.</summary>
        private static async Task MainTab()
        {
            var mode = ChooseMode();
            selectSound.PlaySync();

            GameSettings settings;
            ChatbotTab chat = null; // kept while the player goes round, so the chat is still there when they come back
            try
            {
                while (true)
                {
                    settings = mode switch
                    {
                        SetupMode.Manual => ShowManualSetup(),
                        SetupMode.AiText => await (chat ??= new ChatbotTab()).Run(voiceMode: false),
                        _ => await (chat ??= new ChatbotTab()).Run(voiceMode: true),
                    };
                    if (settings != null)
                    {
                        break;
                    }
                    mode = modes[(Array.IndexOf(modes, mode) + 1) % modes.Length];
                    pickSound.Play();
                }
            }
            finally
            {
                chat?.Dispose();
            }

            LoadingTab();
            PlayTab(settings);
        }

        private static SetupMode ChooseMode()
        {
            ClearConsole(BACKGROUND_GREEN);
            DisplayPlate();

            var rain = new Rain(Console.WindowWidth, Console.WindowHeight, plate);
            rain.Prime();

            // Once the intro sound is over, Snake asks by voice and the answer picks the way. The keys work all the time.
            using var voice = new Voice();
            using var asking = new CancellationTokenSource();
            snakeSpeaks = false;
            var answer = MenuVoice.Run(voice, Sounds.Length("intro.wav"), () => snakeSpeaks = true, asking.Token);
            var shown = false; // the plate is alone while the intro plays

            var cursorOn = true;
            var frame = 0;
            ConsoleKey key;
            do
            {
                while (!Console.KeyAvailable)
                {
                    // Without a voice (no key, no microphone) the options come as soon as that is known
                    if (!shown && (snakeSpeaks || answer.IsCompleted))
                    {
                        shown = true;
                        DisplayMenuOptions(cursorOn);
                    }
                    if (answer.IsCompletedSuccessfully && answer.Result is { } spoken)
                    {
                        return ChooseSpoken(spoken);
                    }
                    rain.Step(); // Glyphs keep falling and the cursor keeps blinking till you press a key
                    Thread.Sleep(RainFrameMilliseconds);
                    if (++frame % CursorBlinkFrames == 0 && shown)
                    {
                        cursorOn = !cursorOn;
                        DisplayMenuOptions(cursorOn);
                    }
                }
                cursorOn = true;
                asking.Cancel(); // a key press means the player chooses by hand
                key = Console.ReadKey(true).Key;
                if (!shown)
                {
                    // The first key only brings the options up
                    shown = true;
                    DisplayMenuOptions(cursorOn);
                    key = default;
                    continue;
                }
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.DownArrow)
                {
                    pickSound.PlaySync();
                    selectedIndex = Math.Clamp(selectedIndex + (key == ConsoleKey.UpArrow ? -1 : 1), 0, modes.Length - 1);
                }
            }
            while (key != ConsoleKey.Enter);
            introSound.Stop();

            return modes[selectedIndex];
        }

        /// <summary>Shows the way the player asked for as picked, then moves on.</summary>
        private static SetupMode ChooseSpoken(SetupAnswer spoken)
        {
            var mode = spoken switch
            {
                SetupAnswer.Manual => SetupMode.Manual,
                SetupAnswer.AiText => SetupMode.AiText,
                _ => SetupMode.AiVoice,
            };
            selectedIndex = Array.IndexOf(modes, mode);
            pickSound.PlaySync();
            DisplayMenuOptions(true);
            Thread.Sleep(500);
            introSound.Stop();
            return modes[selectedIndex];
        }

        private static GameSettings ShowManualSetup()
        {
            ClearConsole(BACKGROUND_GREEN);
            return ManualSetupScreen.Show();
        }

        private static void PlayTab(GameSettings settings)
        {
            bool playAgain;
            do
            {
                ClearConsole(BACKGROUND_GREEN);
                playAgain = new ConsoleGame(settings).Play();
            }
            while (playAgain);
        }

        private static void LoadingTab()
        {
            Console.CursorVisible = false;
            countdownSound.Play();

            ClearConsole(BACKGROUND_GREEN);
            LoadingScreen.Run(Fact);
            countdownSound.Stop();
        }

        private static string MenuText(SetupMode mode, bool selected)
        {
            var name = mode switch
            {
                SetupMode.Manual => "Manual setup",
                SetupMode.AiText => "AI setup - text mode",
                _ => "AI setup - voice mode",
            };
            return (selected ? "> " : "  ") + name + " ";
        }

        private static void DisplayMenuOptions(bool cursorOn)
        {
            var innerWidth = plate.Width - 2;
            var blockWidth = modes.Max(mode => MenuText(mode, false).Length) + 1; // room for the cursor
            var blockLeft = Math.Max(0, (innerWidth - blockWidth) / 2);
            for (int i = 0; i < modes.Length; i++)
            {
                var selected = i == selectedIndex;
                var cursor = selected && cursorOn ? "█" : " ";
                var line = new string(' ', blockLeft) + MenuText(modes[i], selected) + cursor;
                Console.SetCursorPosition(plate.Left + 1, menuTopPosition + i);
                Console.Write(line.PadRight(innerWidth).Pastel(selected ? GREEN : WHITE).PastelBg(BACKGROUND_GREEN));
            }
        }

        private static void DisplayPlate()
        {
            var lines = AsciiArt.Render("S N A K E");
            var artWidth = lines.Max(line => line.Length);
            var menuWidth = modes.Max(mode => MenuText(mode, false).Length) + 1;

            // border, padding, title, gap, menu, padding, border
            var width = Math.Min(Console.WindowWidth - 2, Math.Max(artWidth, menuWidth) + 2 * PlatePadding);
            var height = lines.Length + modes.Length + 5;
            var left = Math.Max(0, (Console.WindowWidth - width) / 2);
            var top = Math.Max(0, (Console.WindowHeight - height) / 2);
            plate = new Rectangle(left, top, width, height);
            menuTopPosition = top + lines.Length + 3;

            var innerWidth = width - 2;
            var horizontal = new string('─', innerWidth);
            WritePlateRow(top, "┌" + horizontal + "┐", PLATE_BORDER);
            for (var row = 1; row < height - 1; row++)
            {
                WritePlateRow(top + row, "│" + new string(' ', innerWidth) + "│", PLATE_BORDER);
            }
            WritePlateRow(top + height - 1, "└" + horizontal + "┘", PLATE_BORDER);

            for (var i = 0; i < lines.Length; i++)
            {
                Console.SetCursorPosition(left + 1, top + 2 + i);
                Console.Write(PadCenter(lines[i], innerWidth).Pastel(WHITE).PastelBg(BACKGROUND_GREEN));
            }
        }

        private static void WritePlateRow(int row, string text, string color)
        {
            Console.SetCursorPosition(plate.Left, row);
            Console.Write(text.Pastel(color).PastelBg(BACKGROUND_GREEN));
        }

        private static string PadCenter(string text, int width)
        {
            var left = Math.Max(0, (width - text.Length) / 2);
            return (new string(' ', left) + text).PadRight(width);
        }

        private static void LoadSounds()
        {
            countdownSound.Load();
            gameOverSound.Load();
            introSound.Load();
            pickSound.Load();
            selectSound.Load();
        }

        private static void ClearConsole(string color)
        {
            Console.Clear();
            var emptyLine = new string(' ', Console.WindowWidth).PastelBg(color);
            for (var i = 1; i < Console.BufferHeight; i++)
            {
                Console.WriteLine(emptyLine);
            }
            Console.SetCursorPosition(0, 0);
        }

        private static void SetupConsole()
        {
            Console.Title = "Snake game";
            Console.OutputEncoding = Encoding.UTF8;
            Console.CursorVisible = false;
        }
    }
}
