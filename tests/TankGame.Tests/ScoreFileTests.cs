using TankGame.Core;
using Xunit;

namespace TankGame.Tests;

public class ScoreFileTests
{
    [Fact]
    public void EverySectionIsAPartOfItsOwn()
    {
        Assert.Equal(["[1]\nscore=30\n", "[2]\nscore=\"\n", "[3]"],
            ScoreFile.Split("[1]\r\nscore=30\r\n\r\n [2]\nscore=\"\n\n[3]"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no sections\nscore=30")]
    public void TextWithoutSectionsHasNoParts(string text) => Assert.Empty(ScoreFile.Split(text));

    [Fact]
    public void ReadsAValidRun() =>
        Assert.Equal(new HighScore(30, 2, "Scout", "2026-12-25"), ScoreFile.Read(30, 2, "Scout", "2026-12-25"));

    [Theory]
    [InlineData(null, 1L, "Scout", "2026-12-25")]
    [InlineData(0L, 1L, "Scout", "2026-12-25")]
    [InlineData(-30L, 1L, "Scout", "2026-12-25")]
    [InlineData(3_000_000_000L, 1L, "Scout", "2026-12-25")]
    [InlineData(30L, null, "Scout", "2026-12-25")]
    [InlineData(30L, 0L, "Scout", "2026-12-25")]
    [InlineData(30L, 3_000_000_000L, "Scout", "2026-12-25")]
    [InlineData(30L, 1L, null, "2026-12-25")]
    [InlineData(30L, 1L, " ", "2026-12-25")]
    [InlineData(30L, 1L, "Sc\nout", "2026-12-25")]
    [InlineData(30L, 1L, "Scout", null)]
    [InlineData(30L, 1L, "Scout", "yesterday")]
    [InlineData(30L, 1L, "Scout", "2026-02-30")]
    public void SkipsARunWithAnImpossibleValue(long? score, long? level, string? tank, string? date) =>
        Assert.Null(ScoreFile.Read(score, level, tank, date));
}
