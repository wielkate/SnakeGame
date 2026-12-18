using System.Diagnostics;

namespace SnakeGame;

/// <summary>Finds programs on the PATH, for the sound and voice features that lean on the system's own players.</summary>
internal static class Tools
{
    /// <summary>The full path of the program, or null when it is not installed.</summary>
    internal static string? Find(string name)
    {
        var extensions = OperatingSystem.IsWindows() ? new[] { ".exe", ".cmd", ".bat", "" } : new[] { "" };
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        foreach (var folder in folders)
        {
            foreach (var extension in extensions)
            {
                var path = Path.Combine(folder.Trim('"'), name + extension);
                if (File.Exists(path))
                {
                    return path;
                }
            }
        }
        return null;
    }

    /// <summary>A program started without a window and without its output. Null when it cannot be started.</summary>
    internal static Process? Start(string program, IEnumerable<string> arguments)
    {
        try
        {
            var process = Process.Start(Info(program, arguments));
            if (process != null)
            {
                // Nobody reads these, and a full pipe would stop the program
                process.OutputDataReceived += (_, _) => { };
                process.ErrorDataReceived += (_, _) => { };
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }
            return process;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Start settings for a program without a window and with all three streams redirected.</summary>
    internal static ProcessStartInfo Info(string program, IEnumerable<string> arguments)
    {
        var info = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }
        return info;
    }

    internal static void Kill(Process? process)
    {
        try
        {
            if (process is { HasExited: false })
            {
                process.Kill(true);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }
}
