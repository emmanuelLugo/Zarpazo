namespace Zarpazo.Update;

/// <summary>The outcome of asking GitHub for newer versions: the one to install next, nothing newer, or a failure.</summary>
/// <param name="Newer">The version to install now: the one right after this one, not the latest.</param>
/// <param name="Pending">Every version newer than this one, oldest first; <paramref name="Newer"/> is among them.</param>
internal sealed record UpdateCheck(ReleaseInfo? Newer, string? Error, IReadOnlyList<ReleaseInfo> Pending)
{
    public static UpdateCheck UpToDate { get; } = new(null, null, []);

    public static UpdateCheck Found(ReleaseInfo next, IReadOnlyList<ReleaseInfo> pending) => new(next, null, pending);

    public static UpdateCheck Failed(string message) => new(null, message, []);

    public bool IsFailure => Error != null;
}
