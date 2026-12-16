namespace SnakeGame.Core;

public enum SpeechEvent { None, Started, Ended }

/// <summary>
/// Tells from the microphone level when the player starts and stops talking, so no key press is needed.
/// The caller feeds it the level and the time on every tick.
/// </summary>
public sealed class SpeechDetector
{
    public const float DefaultThreshold = 0.02f;
    public const double DefaultSilenceSeconds = 1.0;

    private readonly float threshold;
    private readonly double silenceSeconds;
    private double started;
    private double lastLoud;

    public SpeechDetector(float threshold = DefaultThreshold, double silenceSeconds = DefaultSilenceSeconds)
    {
        this.threshold = threshold;
        this.silenceSeconds = silenceSeconds;
    }

    public bool Speaking { get; private set; }

    /// <summary>Seconds from the first to the last loud moment of the last utterance, without the closing silence.</summary>
    public double Duration => lastLoud - started;

    /// <param name="level">Loudness from 0 to 1.</param>
    /// <param name="seconds">A clock that only goes forward.</param>
    public SpeechEvent Feed(float level, double seconds)
    {
        if (level >= threshold)
        {
            lastLoud = seconds;
            if (Speaking)
            {
                return SpeechEvent.None;
            }
            Speaking = true;
            started = seconds;
            return SpeechEvent.Started;
        }

        if (Speaking && seconds - lastLoud >= silenceSeconds)
        {
            Speaking = false;
            return SpeechEvent.Ended;
        }
        return SpeechEvent.None;
    }

    /// <summary>Forgets an utterance in progress, for when the microphone was off for a while.</summary>
    public void Reset() => Speaking = false;
}
