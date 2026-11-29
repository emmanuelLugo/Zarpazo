using Zarpazo.Recording;

namespace Zarpazo.Tests;

public class ClickGuardTests
{
    private static CursorClick Click(double down, double? up = null) =>
        new((long)(down * 1000), (long)((up ?? down) * 1000), 0, 0, ClickButton.Left);

    [Fact]
    public void The_moments_around_a_click_are_left_in()
    {
        var pauses = ClickGuard.Spare([(0, 2), (10, 20)], [Click(13), Click(14), Click(16, 17)]);

        // 13 and 14 run together (12.5-15); the drag keeps 15.5-18.
        Assert.Equal([(0, 2), (10, 12.5), (15, 15.5), (18, 20)], pauses);
    }

    [Fact]
    public void A_pause_taken_up_by_clicks_goes_and_one_without_them_stays_as_it_is()
    {
        Assert.Empty(ClickGuard.Spare([(1, 2)], [Click(1.5)]));
        Assert.Empty(ClickGuard.Spare([(10, 11.7)], [Click(10.7)])); // 0.2 s before: not worth a cut
        Assert.Equal([(5, 5.1)], ClickGuard.Spare([(5, 5.1)], [Click(30)]));
    }
}
