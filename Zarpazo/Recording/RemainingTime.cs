namespace Zarpazo.Recording;

/// <summary>
/// How long a job has left, from how fast it advanced over the last few seconds: making a video goes through phases of
/// different speeds (joining the pieces, then drawing every picture), so the average from the start would stay wrong.
/// </summary>
internal sealed class RemainingTime
{
    private const double Window = 10; // seconds the speed is measured over
    private const double Settle = 2; // before this long, any figure would be a guess

    private readonly Queue<(double Time, double Progress)> _seen = new();

    /// <param name="time">Seconds since the job started.</param>
    /// <param name="progress">0 to 1.</param>
    /// <returns>Seconds left; null while it cannot be told.</returns>
    public double? Update(double time, double progress)
    {
        _seen.Enqueue((time, progress));
        while (_seen.Count > 2 && time - _seen.Peek().Time > Window)
        {
            _seen.Dequeue();
        }
        (double first, double from) = _seen.Peek();
        return time >= Settle && time > first && progress > from && progress < 1
            ? (1 - progress) * (time - first) / (progress - from)
            : null;
    }
}
