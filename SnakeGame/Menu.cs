using System;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Figgle;
using Pastel;
using static SnakeGame.Colors;
using static SnakeGame.Enum;
using static SnakeGame.Parameters;
using static SnakeGame.Sounds;

namespace SnakeGame
{
    internal class Menu
    {
        private static readonly SetupMode[] modes = { SetupMode.AI, SetupMode.Manual };
        private static readonly string asciiChars = " @B%8&WM#*oahkbdpqwmZO0QLCJUYXzcvunxrjft/\\|()1{}[]?-_+~<>i!lI;:,\"^`'. ";
        private static readonly Bitmap image = new Bitmap("snake.png");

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
            DisplayImage();

            var hintPosition = 0;
            do
            {
                while (!Console.KeyAvailable)
                {
                    hintPosition = DisplayWelcomeText(); // Blinking till you press the key
                }
            }
            while (Console.ReadKey(true).Key != ConsoleKey.Enter);
            menuTopPosition = hintPosition > 0 ? hintPosition : menuTopPosition + 3;
            ClearConsoleAtLine(menuTopPosition);
            introSound.Stop();

            ConsoleKey key;
            do
            {
                DisplayMenuOptions();
                key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.DownArrow)
                {
                    pickSound.PlaySync();
                    selectedIndex = SelectIndex(key);
                }
            }
            while (key != ConsoleKey.Enter);

            await StartGame(modes[selectedIndex]);
        }

        private static async Task StartGame(SetupMode mode)
        {
            selectSound.PlaySync();
            if (mode == SetupMode.AI)
            {
                await ChatbotTab.TabAsync();
            }
            else
            {
                CustomTab.Tab();
            }
            LoadingTab();
            PlayTab();
        }

        private static void PlayTab()
        {
            var offset = new string(' ', BOARD_WIDTH);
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

            try
            {
                SnakeGame.Play(scoreRow);
            }
            catch (Exception e)
            {
                Console.WriteLine(e.Message);
            }
        }

        private static void LoadingTab()
        {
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

        private static int SelectIndex(ConsoleKey key)
        {
            switch (key)
            {
                case ConsoleKey.UpArrow when selectedIndex != 0:
                    return --selectedIndex;
                case ConsoleKey.DownArrow when selectedIndex != modes.Length - 1:
                    return ++selectedIndex;
                default:
                    return selectedIndex;
            }
            ;
        }

        private static void DisplayMenuOptions()
        {
            Console.SetCursorPosition(0, menuTopPosition);
            for (int i = 0; i < modes.Length; i++)
            {
                var color = (i == selectedIndex) ? GREEN : WHITE;
                var option = $"<< {modes[i]} setup >>";
                var padding = Center(option).Substring(0, Center(option).Length - option.Length);
                Console.WriteLine(padding.PastelBg(BACKGROUND_GREEN) + option.Pastel(color).PastelBg(BACKGROUND_GREEN));
            }
        }

        private static int DisplayWelcomeText()
        {
            var lines = FiggleFonts.CyberSmall.Render("Welcome").Split('\n').Select(line => line.TrimEnd()).ToArray();
            var artLines = lines.Where(line => line.Length > 0).ToArray();
            var artLeft = artLines.Min(line => line.Length - line.TrimStart().Length);
            var artWidth = artLines.Max(line => line.Length) - artLeft;
            var artPadding = new string(' ', Math.Max(0, (Console.WindowWidth - artWidth) / 2));
            var title = string.Join(Environment.NewLine,
                lines.Select(line => line.Length > 0 ? artPadding + line.Substring(artLeft) : line));
            var text = Center("[Press ENTER to start.]");
            var delay = 100;
            string[] greyShadows = { BLACK, DARK_GREY, GREY, WHITE };
            var hintRow = 0;

            foreach (var color in greyShadows)
            {
                Console.SetCursorPosition(0, menuTopPosition);
                Console.WriteLine(title.Pastel(color).PastelBg(BACKGROUND_GREEN));
                hintRow = Console.CursorTop;
                Console.WriteLine(text.Pastel(WHITE).PastelBg(BACKGROUND_GREEN));
                Thread.Sleep(delay);
            }
            return hintRow;
        }

        private static void DisplayImage()
        {
            var ratio = 2 * image.Width / image.Height; // char size is 16 px wide x 8 px hight
            var height = Console.WindowHeight - 8; // 8 is menu size
            var width = height * ratio;

            using (var resizedImage = new Bitmap(image, new Size(width, height)))
            {
                for (var i = 0; i < height; i++)
                {
                    for (var j = 0; j < width; j++)
                    {
                        var pixelColor = resizedImage.GetPixel(j, i);
                        var greyValue = (int)((pixelColor.G + pixelColor.B + pixelColor.R) / 3.0);
                        var asciiIndex = greyValue * (asciiChars.Length - 1) / 255;
                        var asciiValue = char.ToString(asciiChars[asciiIndex]);
                        var coloredValue = asciiValue.Pastel(Color.FromArgb(pixelColor.R, pixelColor.G, pixelColor.B)).PastelBg(BACKGROUND_GREEN);
                        Console.Write(coloredValue);
                    }
                    Console.WriteLine();
                }
                menuTopPosition = ++height;
            }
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

        private static void ClearConsoleAtLine(int line)
        {
            Console.SetCursorPosition(0, line);
            Console.WriteLine(new string(' ', Console.WindowWidth).PastelBg(BACKGROUND_GREEN));
        }

        private static void SetupConsole()
        {
            Console.Title = CONSOLE_TITLE;
            Console.OutputEncoding = Encoding.UTF8;
            Console.CursorVisible = false;
        }
    }
}
