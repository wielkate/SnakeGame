using Xunit;

namespace SnakeGame.Tests;

public class HalfBlocksTests
{
    [Fact]
    public void Mix_ReturnsTheEndsAndTheMiddle()
    {
        Assert.Equal("000000", HalfBlocks.Mix("000000", "ffffff", 0));
        Assert.Equal("ffffff", HalfBlocks.Mix("000000", "ffffff", 1));
        Assert.Equal("808080", HalfBlocks.Mix("000000", "ffffff", 0.5));
    }

    [Fact]
    public void Row_JoinsNeighboursWithTheSameColors()
    {
        var row = HalfBlocks.Row((x, y) => "ff0000", 0, 0, 3);
        Assert.Equal(1, row.Split("\u001b[38;2;255;0;0m").Length - 1);
    }
}
