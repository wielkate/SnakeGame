namespace SnakeGame.Tests;

public class AsciiArtTests
{
    [Fact]
    public void The_title_has_a_blank_row_above_and_below_and_rows_of_one_length()
    {
        var lines = AsciiArt.Render("S N A K E");

        Assert.Equal("", lines[0]);
        Assert.Equal("", lines[^1]);
        var art = lines.Skip(1).Take(lines.Length - 2).ToList();
        Assert.True(art.Count > 3);
        Assert.All(art, line => Assert.Equal(art[0].Length, line.Length));
        Assert.All(art, line => Assert.False(string.IsNullOrWhiteSpace(line)));
    }

    [Fact]
    public void A_number_is_drawn_too()
    {
        Assert.True(AsciiArt.Render("120").Length > 3);
    }

    [Fact]
    public void The_gradient_runs_from_the_first_color_to_the_last()
    {
        Assert.Equal(0, AsciiArt.GradientIndex(0, 10, 7));
        Assert.Equal(6, AsciiArt.GradientIndex(9, 10, 7));
        Assert.All(Enumerable.Range(0, 10), row => Assert.InRange(AsciiArt.GradientIndex(row, 10, 7), 0, 6));
        Assert.Equal(0, AsciiArt.GradientIndex(0, 1, 7));
    }
}
