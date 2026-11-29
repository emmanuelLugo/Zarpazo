namespace Zarpazo.Recording;

/// <summary>
/// Keeps the pauses where something was being done: nobody talks, but a click shows the picture is worth keeping, with a
/// moment before to see the pointer arrive and one after to see what happened.
/// </summary>
internal static class ClickGuard
{
    private const double Before = 0.5; // seconds kept before a button goes down
    private const double After = 1.0; // and after it comes back up
    private const double WorthCutting = 0.3; // what is left of a pause is not worth a cut when shorter than this

    /// <summary>The <paramref name="pauses"/> less the moments around the <paramref name="clicks"/>; both in order.</summary>
    /// <param name="pauses">In seconds of the recording.</param>
    public static IReadOnlyList<(double Start, double End)> Spare(IReadOnlyList<(double Start, double End)> pauses, IReadOnlyList<CursorClick> clicks)
    {
        var left = new List<(double Start, double End)>();
        foreach ((double start, double end) in pauses)
        {
            double from = start;
            bool whole = true;
            foreach (CursorClick click in clicks)
            {
                double busyFrom = click.TimeMs / 1000.0 - Before;
                double busyTo = Math.Max(click.TimeMs, click.EndMs) / 1000.0 + After;
                if (busyTo <= from || busyFrom >= end)
                {
                    continue;
                }
                if (busyFrom - from >= WorthCutting)
                {
                    left.Add((from, busyFrom));
                }
                from = busyTo;
                whole = false;
            }
            if (whole || end - from >= WorthCutting)
            {
                left.Add((from, end));
            }
        }
        return left;
    }
}
