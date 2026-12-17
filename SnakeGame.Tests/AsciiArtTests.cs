namespace SnakeGame.Tests;

public class AsciiArtTests
{
    [Fact]
    public void The_title_is_big_blocks_with_a_blank_row_above_and_below()
    {
        var lines = AsciiArt.Render("SNAKE", gap: 2);

        Assert.Equal(AsciiArt.GlyphHeight + 2, lines.Length);
        Assert.Equal("", lines[0]);
        Assert.Equal("", lines[^1]);
        Assert.All(lines.Skip(1).Take(AsciiArt.GlyphHeight), line => Assert.Contains('█', line));
        Assert.Equal(5 * AsciiArt.GlyphWidth + 4 * 2, lines[1].Length);
    }

    [Fact]
    public void Every_row_of_a_text_is_equally_long()
    {
        var lines = AsciiArt.Render("0123456789", padded: false);

        Assert.Equal(AsciiArt.GlyphHeight, lines.Length);
        Assert.All(lines, line => Assert.Equal(10 * AsciiArt.GlyphWidth + 9, line.Length));
    }

    [Fact]
    public void Every_digit_and_every_letter_of_the_title_is_in_the_font()
    {
        foreach (var ch in "0123456789SNAKE")
        {
            Assert.Contains('█', string.Concat(AsciiArt.Render(ch.ToString(), padded: false)));
        }
    }

    [Fact]
    public void A_score_of_three_digits_fits_the_panel()
    {
        Assert.True(AsciiArt.Render("999", padded: false)[0].Length <= 26);
    }

    [Fact]
    public void A_character_the_font_does_not_have_is_a_blank()
    {
        var lines = AsciiArt.Render("?", padded: false);

        Assert.All(lines, line => Assert.Equal(new string(' ', AsciiArt.GlyphWidth), line));
    }
}
