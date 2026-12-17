using System.Runtime.InteropServices;
using System.Text;

namespace SnakeGame;

/// <summary>Gets the terminal ready for drawing and puts it back as it was, also when the player presses Ctrl+C.</summary>
internal static class Terminal
{
    private const string EnterScreen = "\u001b[?1049h"; // the game gets its own screen, the shell's text comes back afterwards
    private const string LeaveScreen = "\u001b[?1049l";
    private const string ShowCursor = "\u001b[?25h";
    private const string HideCursor = "\u001b[?25l";

    private static bool entered;

    /// <summary>True when keys can be read and the screen can be drawn on, not when input or output is piped.</summary>
    internal static bool IsInteractive => !Console.IsInputRedirected && !Console.IsOutputRedirected;

    internal static void EnableColors()
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        const int StdOutput = -11;
        const uint VirtualTerminalProcessing = 0x0004;
        var handle = GetStdHandle(StdOutput);
        if (GetConsoleMode(handle, out var mode))
        {
            SetConsoleMode(handle, mode | VirtualTerminalProcessing);
        }
    }

    /// <summary>Switches to the game screen. <see cref="Leave"/> undoes it, and is also run on Ctrl+C and exit.</summary>
    internal static void Enter()
    {
        EnableColors();
        if (entered)
        {
            return;
        }
        entered = true;
        Console.CancelKeyPress += (_, _) => Leave();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Leave();
        Console.Write(EnterScreen + HideCursor);
    }

    internal static void Leave()
    {
        if (!entered)
        {
            return;
        }
        entered = false;
        Console.Write(Ansi.Reset + ShowCursor + LeaveScreen);
    }

    /// <summary>Paints the whole window in one color and puts the cursor in the corner.</summary>
    internal static void Clear(string hexColor)
    {
        var line = new string(' ', Console.WindowWidth).PastelBg(hexColor);
        var screen = new StringBuilder("\u001b[H");
        for (var row = 0; row < Console.WindowHeight; row++)
        {
            screen.Append(line);
            if (row < Console.WindowHeight - 1)
            {
                screen.Append("\r\n");
            }
        }
        Console.Write(screen.Append("\u001b[H"));
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int handle);

    [DllImport("kernel32.dll")]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll")]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}
