namespace SnakeGame.Tests;

public class VoiceHelperTests
{
    [Fact]
    public void The_first_DirectShow_microphone_is_found_in_ffmpegs_listing()
    {
        const string listing = """
            [dshow @ 000001] DirectShow video devices (some may be both video and audio devices)
            [dshow @ 000001]  "Integrated Camera" (video)
            [dshow @ 000001]     Alternative name "@device_pnp_\\?\usb#vid_04f2"
            [dshow @ 000001] DirectShow audio devices
            [dshow @ 000001]  "Microphone (Realtek High Definition Audio)" (audio)
            [dshow @ 000001]  "Stereo Mix (Realtek High Definition Audio)" (audio)
            """;

        Assert.Equal("Microphone (Realtek High Definition Audio)", Voice.ParseWindowsMicrophone(listing));
    }

    [Fact]
    public void No_audio_device_gives_null()
    {
        Assert.Null(Voice.ParseWindowsMicrophone("""[dshow @ 000001]  "Integrated Camera" (video)"""));
        Assert.Null(Voice.ParseWindowsMicrophone(""));
    }

    [Fact]
    public void Silence_is_zero_and_full_scale_is_one()
    {
        Assert.Equal(0f, Voice.Loudness(new byte[3200], 3200));
        Assert.Equal(0f, Voice.Loudness([], 0));

        var loud = new byte[3200];
        for (var i = 0; i < loud.Length; i += 2)
        {
            BitConverter.GetBytes(short.MinValue).CopyTo(loud, i);
        }
        Assert.InRange(Voice.Loudness(loud, loud.Length), 0.99f, 1.01f);
    }

    [Fact]
    public void Half_the_amplitude_is_half_the_level()
    {
        var half = new byte[3200];
        for (var i = 0; i < half.Length; i += 2)
        {
            BitConverter.GetBytes((short)16384).CopyTo(half, i);
        }

        Assert.InRange(Voice.Loudness(half, half.Length), 0.49f, 0.51f);
    }
}
