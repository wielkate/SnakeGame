using System.Diagnostics;
using SnakeGame.Core;

namespace SnakeGame;

/// <summary>
/// The AI setup by voice. The microphone is always open: speech is found by its level, Snake answers aloud, and
/// the lines of the talk are printed. Enter plays with what is settled, Esc leaves.
/// </summary>
internal sealed class VoiceChat(ChatSession session, Voice voice, GameSettings defaults)
{
    private const int FrameMilliseconds = 50;
    private const double PrerollSeconds = 0.4; // kept from before the first loud moment, so no first word is lost
    private const double MinSpeechSeconds = 0.3;

    internal enum Outcome { Play, Leave, Switch }

    private enum Phase { Listening, Hearing, Thinking, Speaking }

    private readonly SpeechDetector detector = new();
    private readonly int prerollBytes = (int)(OpenRouterAudioClient.PcmSampleRate * 2 * PrerollSeconds);

    private volatile Phase phase = Phase.Listening;
    private volatile bool launch; // the last answer settled the last topic
    private CancellationTokenSource? turn;
    private Task turnTask = Task.CompletedTask;
    private long speechStart;
    private Phase shown = (Phase)(-1);

    /// <summary>What to play with. Meaningful when <see cref="RunAsync"/> returned <see cref="Outcome.Play"/>.</summary>
    internal GameSettings Settings => session.Draft.ToSettings(defaults);

    /// <summary>Listens and answers until the player starts the game, leaves, or the microphone fails (<see cref="Outcome.Switch"/>).</summary>
    internal async Task<Outcome> RunAsync()
    {
        Console.WriteLine("AI setup by voice. Just talk. Press Enter to play with what is settled, Esc to leave.".Pastel(Colors.STONE));
        Console.WriteLine();

        try
        {
            voice.StartListening();
        }
        catch (Exception e)
        {
            // The chat carries on by typing, and says why
            Console.WriteLine($"Microphone failed: {e.Message}".Pastel(Colors.YELLOW));
            return Outcome.Switch;
        }

        Line("snake", ChatSession.Greeting);
        turn = new CancellationTokenSource();
        phase = Phase.Speaking;
        turnTask = Say(ChatSession.Greeting, turn.Token);

        var clock = Stopwatch.StartNew();
        try
        {
            while (true)
            {
                while (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.Escape)
                    {
                        return Outcome.Leave;
                    }
                    if (key is ConsoleKey.Enter or ConsoleKey.Tab)
                    {
                        return Outcome.Play;
                    }
                }

                Listen(clock.Elapsed.TotalSeconds);
                if (launch && phase == Phase.Listening)
                {
                    // The answer has been read aloud, so the game can start
                    return Outcome.Play;
                }
                ShowStatus();
                await Task.Delay(FrameMilliseconds);
            }
        }
        finally
        {
            await Stop();
            Console.Write("\r\u001b[2K");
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
            Warn($"Voice failed: {ChatSession.Sentence(e.Message)} Speak again, or press Esc and use: snake play --ai");
            return;
        }

        if (heard.Length == 0)
        {
            Warn("I could not make that out. Say it again.");
            return;
        }

        Line("you", heard.Length > ChatSession.MaxLength ? heard[..ChatSession.MaxLength] : heard);
        var wasReady = session.Ready;
        Turn answer;
        try
        {
            answer = await session.AskAsync(heard, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (answer.Failed)
        {
            Warn($"AI setup failed: {ChatSession.Sentence(answer.Error)} Say it again, or press Enter to play.");
            return;
        }

        Line("snake", answer.Reply!);
        Status($"{session.Draft.SettledCount} of {SettingsDraft.TopicCount} set");
        launch = session.Ready && !wasReady;
        phase = Phase.Speaking;
        await Say(answer.Reply!, cancellationToken);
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

    private void ShowStatus()
    {
        var now = phase;
        if (now == shown)
        {
            return;
        }
        shown = now;
        Status(now switch
        {
            Phase.Hearing => "hearing you...",
            Phase.Thinking => "thinking...",
            Phase.Speaking => "speaking...",
            _ => "listening...",
        });
    }

    private static readonly object Screen = new();

    private static void Status(string text)
    {
        lock (Screen)
        {
            Console.Write("\r\u001b[2K" + text.Pastel(Colors.STONE));
        }
    }

    private void Line(string who, string text)
    {
        lock (Screen)
        {
            Console.WriteLine("\r\u001b[2K" + (who == "snake" ? "snake> ".Pastel(Colors.RAIN_HEAD) : "you> ".Pastel(Colors.GREEN)) + text);
            shown = (Phase)(-1); // the status line is gone, draw it again
        }
    }

    private void Warn(string text)
    {
        lock (Screen)
        {
            Console.WriteLine("\r\u001b[2K" + text.Pastel(Colors.YELLOW));
            shown = (Phase)(-1);
        }
    }
}
