#nullable disable
using System.Drawing;
using System.Text;
using SnakeGame.Core;
using static SnakeGame.Colors;
using static SnakeGame.Sounds;

namespace SnakeGame;

/// <summary>The welcome screen: rain falling around a plate with the three ways to set the game up.</summary>
internal static class Menu
{
    private const int RainFrameMilliseconds = 25;
    private const int CursorBlinkFrames = 10;
    private const int PlatePadding = 6;

    // Light at the top of the big letters, darker at the bottom, with a bright stripe that sweeps across now and then
    private static readonly string[] TitleGradient = { "a6efb2", "9ddfaa", "8fd19a", "80c08c", "6fae7c", "5f9a6c", GREEN };

    private static readonly SetupMode[] modes = { SetupMode.Manual, SetupMode.AiText, SetupMode.AiVoice };

    private static int selectedIndex;
    private static volatile bool snakeSpeaks; // the options appear when Snake starts to speak
    private static int menuTopPosition;
    private static Rectangle plate;
    private static string[] titleLines = Array.Empty<string>();
    private static int lastShimmer;

    /// <summary>Shows the menu and returns the way the player picked, by keys or, with a voice key, by speaking.</summary>
    internal static SetupMode Choose(Services services)
    {
        selectedIndex = 0;
        Console.CursorVisible = false;
        introSound.Play();
        var mode = ChooseMode(services);
        selectSound.PlaySync();
        return mode;
    }

    private static SetupMode ChooseMode(Services services)
    {
        Terminal.Clear(BACKGROUND_GREEN);
        DisplayPlate();

        var rain = new Rain(Console.WindowWidth, Console.WindowHeight, plate);
        rain.Prime();

        // Once the intro sound is over, Snake asks by voice and the answer picks the way. The keys work all the time.
        using var asking = new CancellationTokenSource();
        snakeSpeaks = false;
        using var voice = services.HasVoiceKey ? new Voice(services) : null;
        var answer = voice == null
            ? Task.FromResult<SetupAnswer?>(null)
            : MenuVoice.Run(voice, Sounds.Length("intro.wav"), () => snakeSpeaks = true, asking.Token);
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
                DrawTitle(frame / 2);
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
        var lines = titleLines = AsciiArt.Render("SNAKE", gap: 2);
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

        lastShimmer = -1;
        DrawTitle(0);
    }

    /// <summary>Draws the big title. <paramref name="step"/> moves the bright stripe, and a step that was drawn already is skipped.</summary>
    private static void DrawTitle(int step)
    {
        if (step == lastShimmer)
        {
            return;
        }
        lastShimmer = step;

        var innerWidth = plate.Width - 2;
        var stripe = (step % (innerWidth + 24)) - 12;
        for (var i = 0; i < titleLines.Length; i++)
        {
            var text = PadCenter(titleLines[i], innerWidth);
            var row = Math.Clamp(i - 1, 0, TitleGradient.Length - 1); // the blank row above is not part of the letters
            var line = new StringBuilder();
            for (var start = 0; start < text.Length;)
            {
                var color = TitleColor(row, start, stripe);
                var end = start + 1;
                while (end < text.Length && TitleColor(row, end, stripe) == color)
                {
                    end++;
                }
                line.Append(text[start..end].Pastel(color).PastelBg(BACKGROUND_GREEN));
                start = end;
            }
            Console.SetCursorPosition(plate.Left + 1, plate.Top + 2 + i);
            Console.Write(line.ToString());
        }
    }

    // The stripe leans, so it crosses the lower rows a little later than the upper ones
    private static string TitleColor(int row, int column, int stripe)
    {
        var distance = Math.Abs(column - (row * 2) - stripe);
        return distance <= 1 ? SHIMMER_BRIGHT : distance <= 4 ? SHIMMER_SOFT : TitleGradient[row];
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

}
