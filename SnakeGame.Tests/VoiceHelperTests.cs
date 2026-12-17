namespace SnakeGame.Tests;

public class VoiceHelperTests
{
    private static readonly string[] Microphones = ["Microsoft Sound Mapper - Input", "Microphone (Realtek High Defini", "Headset (USB Audio)"];

    [Fact]
    public void Without_a_choice_Windows_records_from_the_first_microphone()
    {
        Assert.Equal(0, WindowsAudio.DeviceNumber(null, Microphones));
        Assert.Equal(0, WindowsAudio.DeviceNumber("  ", Microphones));
    }

    [Fact]
    public void A_number_is_the_device_and_a_name_is_found_by_the_part_given()
    {
        Assert.Equal(2, WindowsAudio.DeviceNumber("2", Microphones));
        Assert.Equal(2, WindowsAudio.DeviceNumber("headset", Microphones));
        Assert.Equal(1, WindowsAudio.DeviceNumber(" Realtek ", Microphones));
    }

    [Fact]
    public void A_name_that_matches_nothing_says_which_microphones_there_are()
    {
        var error = Assert.Throws<InvalidOperationException>(() => WindowsAudio.DeviceNumber("webcam", Microphones));

        Assert.Contains("webcam", error.Message);
        Assert.Contains("Headset (USB Audio)", error.Message);
        Assert.Contains("none", Assert.Throws<InvalidOperationException>(() => WindowsAudio.DeviceNumber("x", [])).Message);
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
