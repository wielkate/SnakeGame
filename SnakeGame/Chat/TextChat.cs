using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// The AI setup as a plain conversation on the command line. The game starts by itself once all six topics are settled,
/// or when the player sends an empty line.
/// </summary>
internal sealed class TextChat(ChatSession session, GameSettings defaults, TextReader input, TextWriter output, bool color)
{
    /// <summary>Returns the settings to play with, or null when the player quit.</summary>
    internal async Task<GameSettings?> RunAsync(CancellationToken cancellationToken = default)
    {
        output.WriteLine(Dim("AI setup. Describe the game you want. Press Enter on an empty line to play, or type /quit to leave."));
        output.WriteLine();
        output.WriteLine(Snake(ChatSession.Greeting));

        while (true)
        {
            output.Write(Paint("you> ", Colors.GREEN));
            var line = (await input.ReadLineAsync(cancellationToken))?.Trim();
            if (line == null || line is "/quit" or "/exit")
            {
                return null;
            }

            if (line.Length == 0 || line == "/play")
            {
                output.WriteLine(Dim(session.Draft.SettledCount == 0 ? "Nothing settled, so the game starts with your defaults." : "Starting with what is settled."));
                return session.Draft.ToSettings(defaults);
            }

            if (color)
            {
                output.Write(Dim("  thinking..."));
            }
            var turn = await session.AskAsync(line, cancellationToken);
            if (color)
            {
                output.Write("\r\u001b[2K");
            }

            if (turn.Failed)
            {
                output.WriteLine(Paint($"AI setup failed: {ChatSession.Sentence(turn.Error)} Say it again, or press Enter to play with what is settled.", Colors.YELLOW));
                continue;
            }

            output.WriteLine(Snake(turn.Reply!));
            output.WriteLine(Dim($"  {session.Draft.SettledCount} of {SettingsDraft.TopicCount} set. {session.Draft.Describe()}"));
            if (session.Ready)
            {
                output.WriteLine(Dim("Everything is settled. Starting the game."));
                return session.Draft.ToSettings(defaults);
            }
        }
    }

    private string Snake(string text) => Paint("snake> ", Colors.RAIN_HEAD) + text;

    private string Dim(string text) => Paint(text, Colors.STONE);

    private string Paint(string text, string hex) => color ? text.Pastel(hex) : text;
}
