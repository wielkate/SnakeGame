using System;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Figgle;
using Pastel;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Enum;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    internal class Menu
    {
        private const int RainFrameMilliseconds = 50;
        private const int CursorBlinkFrames = 10;
        private const int PlatePadding = 6;

        private static readonly SetupMode[] modes = { SetupMode.AI, SetupMode.Manual };

        private static readonly string[] facts =
        {
            "The first Snake-type game was the arcade game Blockade, released by Gremlin in 1976.",
            "Atari brought the Blockade idea to home consoles with Surround in 1977.",
            "In the 1982 arcade game Nibbler, players could score over a billion points.",
            "A Snake game called Nibbles came with MS-DOS as a QBasic sample program.",
            "Nokia made Snake famous by preloading it on the Nokia 6110 in 1997.",
            "Snake II was one of the games on the legendary Nokia 3310."
        };

        private static int selectedIndex = 0;
        private static int menuTopPosition;
        private static Rectangle plate;

        internal static async Task Display()
        {
            SetupConsole();
            LoadSounds();
            introSound.Play();
            await MainTab();
        }

        private static async Task MainTab()
        {
            ClearConsole(BACKGROUND_GREEN);
            DisplayPlate();

            var rain = new Rain(Console.WindowWidth, Console.WindowHeight, plate);
            rain.Prime();

            var cursorOn = true;
            var frame = 0;
            ConsoleKey key;
            do
            {
                DisplayMenuOptions(cursorOn);
                while (!Console.KeyAvailable)
                {
                    rain.Step(); // Glyphs keep falling and the cursor keeps blinking till you press a key
                    Thread.Sleep(RainFrameMilliseconds);
                    if (++frame % CursorBlinkFrames == 0)
                    {
                        cursorOn = !cursorOn;
                        DisplayMenuOptions(cursorOn);
                    }
                }
                cursorOn = true;
                key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.DownArrow)
                {
                    pickSound.PlaySync();
                    selectedIndex = Math.Clamp(selectedIndex + (key == ConsoleKey.UpArrow ? -1 : 1), 0, modes.Length - 1);
                }
            }
            while (key != ConsoleKey.Enter);
            introSound.Stop();

            await StartGame(modes[selectedIndex]);
        }

        private static async Task StartGame(SetupMode mode)
        {
            selectSound.PlaySync();
            var settings = mode == SetupMode.AI ? await ChatbotTab.TabAsync() : CustomTab.Tab();
            LoadingTab();
            PlayTab(settings);
        }

        private static void PlayTab(GameSettings settings)
        {
            var offset = new string(' ', settings.BoardWidth * 2);
            var title = $@"                                                                                                                                                                                                                                                                                      
{offset}                      __    __    __    __
{offset}                     /  \  /  \  /  \  /  \
{offset}____________________/  __\/  __\/  __\/  __\________________________
{offset}___________________/  /__/  /__/  /__/  /___________________________
{offset}                   | / \   / \   / \   / \  \____
{offset}                   |/   \_/   \_/   \_/   \    o \
{offset}                                           \_____/--<";
            var text = $@"
{offset} Get ready to slither, eat, and grow! 
{offset} Guide your snake across the board using arrows, gobbling up treats 
{offset} to grow longer and score higher. 
{offset} But watch out — running into walls, obstacles or your own tail 
{offset} will end the game!

{offset} Hope you enjoy playing the game as much as I enjoyed developing it!
{offset} Happy snake guiding!
";
            Console.Clear();
            Console.WriteLine(title.Pastel(GREEN));
            Console.WriteLine(text.Pastel(BROWN));
            var scoreRow = Console.CursorTop;
            Console.WriteLine($"{offset} {"Your score is 0".Pastel(BLUE)}");

            new ConsoleGame(settings, scoreRow).Play();
        }

        private static void LoadingTab()
        {
            Console.CursorVisible = false; // Spectre shows the cursor again after its screens
            countdownSound.Play();
            var delay = 40;
            var barLength = 100;
            var offset = new string(' ', (Console.WindowWidth - barLength) / 2);
            var fact = facts[new Random().Next(facts.Length)];

            ClearConsole(BACKGROUND_GREEN);
            Console.SetCursorPosition(0, (Console.WindowHeight / 2) - 8);
            Console.WriteLine(Center("Loading...").PastelBg(BACKGROUND_GREEN));
            Console.WriteLine();
            Console.WriteLine(Center($"Did you know? {fact}").PastelBg(BACKGROUND_GREEN));
            for (var i = 0; i <= barLength; i++)
            {
                var fillPart = new string(' ', i).PastelBg(DARK_BROWN);
                var emptyPart = new string(' ', barLength - i).PastelBg(BROWN);
                Console.SetCursorPosition(0, Console.WindowHeight / 2);
                Console.WriteLine($"{offset}{fillPart}{emptyPart} {i,3}%".PastelBg(BACKGROUND_GREEN));
                Thread.Sleep(delay);
            }
            countdownSound.Stop();
        }

        private static string Center(string text)
        {
            return new string(' ', Math.Max(0, (Console.WindowWidth - text.Length) / 2)) + text;
        }

        private static string MenuText(SetupMode mode, bool selected)
        {
            return (selected ? "> " : "  ") + $"{mode} setup";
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
            var lines = FiggleFonts.CyberSmall.Render("Snake").Split('\n').Select(line => line.TrimEnd()).Where(line => line.Length > 0).ToArray();
            var artLeft = lines.Min(line => line.Length - line.TrimStart().Length);
            var artWidth = lines.Max(line => line.Length) - artLeft;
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
                Console.Write(PadCenter(lines[i].Substring(artLeft), innerWidth).Pastel(WHITE).PastelBg(BACKGROUND_GREEN));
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
