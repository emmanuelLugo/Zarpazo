using Zarpazo.Recording;

namespace Zarpazo.Tests;

public class RemainingTimeTests
{
    [Fact]
    public void Says_nothing_at_first_and_then_follows_the_recent_speed()
    {
        var remaining = new RemainingTime();

        Assert.Null(remaining.Update(0, 0));
        Assert.Null(remaining.Update(1, 0.1));
        Assert.Equal(16, remaining.Update(4, 0.2)!.Value, 6);

        // Ten times slower from here on: the fast start is forgotten.
        double? left = null;
        for (int second = 5; second <= 30; second++)
        {
            left = remaining.Update(second, 0.2 + (second - 4) * 0.005);
        }
        Assert.Equal((1 - 0.33) / 0.005, left!.Value, 6);
    }
}
