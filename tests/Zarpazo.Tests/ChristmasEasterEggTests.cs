using Zarpazo.Christmas;

namespace Zarpazo.Tests;

public class ChristmasEasterEggTests
{
    [Theory]
    [InlineData(2026, 12, 21, true)]
    [InlineData(2026, 12, 24, true)]
    [InlineData(2026, 12, 26, true)]
    [InlineData(2027, 12, 24, true)]
    [InlineData(2026, 12, 20, false)]
    [InlineData(2026, 12, 27, false)]
    [InlineData(2026, 12, 2, false)]
    [InlineData(2026, 11, 24, false)]
    [InlineData(2026, 7, 24, false)]
    public void PlaysOnlyFromThe21stToThe26thOfDecember(int year, int month, int day, bool expected) =>
        Assert.Equal(expected, ChristmasEasterEgg.IsActive(new DateTime(year, month, day), forced: false));

    [Fact]
    public void TheStartArgumentPlaysItAnyDay() =>
        Assert.True(ChristmasEasterEgg.IsActive(new DateTime(2026, 7, 1), forced: true));
}
