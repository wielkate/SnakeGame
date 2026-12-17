namespace SnakeGame.Core;

/// <summary>The moving bars of the voice screen, as numbers. The console app only turns them into characters.</summary>
public static class VoiceWaves
{
    private const double StepsPerSecond = 10;

    /// <summary>
    /// How tall bar <paramref name="bar"/> of <paramref name="bars"/> is right now, from 0 to 1, like a recording
    /// of speech: bursts of tall thin bars with quiet gaps between them, drifting sideways. The sides fade out.
    /// </summary>
    public static double Bar(int bar, int bars, double seconds)
    {
        var x = bars <= 1 ? 0.5 : bar / (double)(bars - 1);
        var bursts = (0.5 + 0.5 * Math.Sin(2 * Math.PI * 2.3 * x - seconds * 1.6))
            * (0.5 + 0.5 * Math.Sin(2 * Math.PI * 3.7 * x + seconds * 1.1));
        var taper = Math.Pow(Math.Sin(Math.PI * x), 0.5);

        // Each bar jumps to a new random height a few times a second, smoothly
        var step = seconds * StepsPerSecond;
        var from = Math.Floor(step);
        var blend = step - from;
        var spike = Noise(bar, (long)from) * (1 - blend) + Noise(bar, (long)from + 1) * blend;

        return Math.Clamp(Math.Pow(bursts, 0.7) * (0.2 + 0.8 * spike) * taper, 0, 1);
    }

    /// <summary>How strong the voice sounds right now, from 0.2 to 1. It rises and falls like words do.</summary>
    public static double Loudness(double seconds) =>
        0.6 + 0.4 * Math.Sin(seconds * 7.0) * Math.Sin(seconds * 2.9 + 0.5);

    /// <summary>The same number for the same bar and step, spread evenly from 0 to 1.</summary>
    private static double Noise(int bar, long step)
    {
        var value = Math.Sin(bar * 12.9898 + step * 78.233) * 43758.5453;
        return value - Math.Floor(value);
    }
}
