using SnakeGame.Core;

namespace SnakeGame.Tests;

public class SpeechDetectorTests
{
    [Fact]
    public void Starts_on_the_first_loud_moment_and_ends_after_the_silence()
    {
        var detector = new SpeechDetector(threshold: 0.05f, silenceSeconds: 1.0);

        Assert.Equal(SpeechEvent.None, detector.Feed(0.01f, 0.0));
        Assert.Equal(SpeechEvent.Started, detector.Feed(0.2f, 0.1));
        Assert.True(detector.Speaking);
        Assert.Equal(SpeechEvent.None, detector.Feed(0.2f, 0.5));
        Assert.Equal(SpeechEvent.None, detector.Feed(0.01f, 1.0));
        Assert.Equal(SpeechEvent.Ended, detector.Feed(0.01f, 1.5));
        Assert.False(detector.Speaking);
    }

    [Fact]
    public void A_short_pause_does_not_end_the_utterance()
    {
        var detector = new SpeechDetector(threshold: 0.05f, silenceSeconds: 1.0);

        detector.Feed(0.2f, 0.0);
        Assert.Equal(SpeechEvent.None, detector.Feed(0.01f, 0.6));
        Assert.Equal(SpeechEvent.None, detector.Feed(0.2f, 0.7));
        Assert.Equal(SpeechEvent.None, detector.Feed(0.01f, 1.5));
        Assert.True(detector.Speaking);
    }

    [Fact]
    public void Duration_leaves_out_the_closing_silence()
    {
        var detector = new SpeechDetector(threshold: 0.05f, silenceSeconds: 1.0);

        detector.Feed(0.2f, 2.0);
        detector.Feed(0.2f, 2.8);
        detector.Feed(0.01f, 3.9);

        Assert.Equal(0.8, detector.Duration, 3);
    }

    [Fact]
    public void Reset_drops_an_utterance_in_progress()
    {
        var detector = new SpeechDetector(threshold: 0.05f, silenceSeconds: 1.0);

        detector.Feed(0.2f, 0.0);
        detector.Reset();

        Assert.False(detector.Speaking);
        Assert.Equal(SpeechEvent.None, detector.Feed(0.01f, 5.0));
    }
}

public class VoiceWavesTests
{
    [Fact]
    public void Bars_stay_between_nothing_and_full_height()
    {
        for (var seconds = 0.0; seconds < 10; seconds += 0.37)
        {
            for (var bar = 0; bar < 160; bar++)
            {
                Assert.InRange(VoiceWaves.Bar(bar, 160, seconds), 0.0, 1.0);
            }
        }
    }

    [Fact]
    public void Bars_move_over_time_and_differ_from_each_other()
    {
        var now = Enumerable.Range(0, 100).Select(bar => VoiceWaves.Bar(bar, 100, 1.0)).ToList();
        var later = Enumerable.Range(0, 100).Select(bar => VoiceWaves.Bar(bar, 100, 1.5)).ToList();

        Assert.NotEqual(now, later);
        Assert.True(now.Distinct().Count() > 50);
    }

    [Fact]
    public void Loudness_stays_between_a_whisper_and_full_strength()
    {
        for (var seconds = 0.0; seconds < 20; seconds += 0.013)
        {
            Assert.InRange(VoiceWaves.Loudness(seconds), 0.2 - 1e-9, 1.0 + 1e-9);
        }
    }
}
