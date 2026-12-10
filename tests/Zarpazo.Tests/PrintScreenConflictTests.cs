using Zarpazo.Shell;

namespace Zarpazo.Tests;

public sealed class PrintScreenConflictTests
{
    [Theory]
    [InlineData(1, false, true)]
    [InlineData(0, true, false)]
    [InlineData(null, true, true)] // Windows 11 as it comes
    [InlineData(null, false, false)] // Windows 10 as it comes
    public void Knows_when_Windows_has_Print_Screen_for_itself(int? value, bool onByDefault, bool expected) =>
        Assert.Equal(expected, PrintScreenConflict.IsOn(value, onByDefault));
}
