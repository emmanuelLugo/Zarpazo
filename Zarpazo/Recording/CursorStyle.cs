namespace Zarpazo.Recording;

/// <summary>
/// How the pointer is drawn on an edited video, like Recordly: videos are recorded without it, and the editor draws its own
/// from the recorded track, bigger, gliding instead of jumping, leaning as it moves and reacting to clicks.
/// </summary>
/// <param name="Visible">Off, the video has no pointer at all.</param>
/// <param name="Size">How big, times the pointer on screen (<see cref="MinSize"/> to <see cref="MaxSize"/>).</param>
/// <param name="Smoothing">0 follows the hand exactly; 1 glides the most.</param>
/// <param name="Sway">0 keeps the arrow upright; 1 leans it the most as it moves sideways.</param>
/// <param name="Bounce">The pointer shrinks a moment when it clicks, as if pressed.</param>
/// <param name="Tint">The colour of the click effects.</param>
/// <param name="Halo">A soft circle of the tint goes with the pointer all the time, to follow it by.</param>
/// <param name="HideWhenIdle">The pointer fades away after standing still a while, and is back by the time it moves.</param>
/// <param name="Fill">The pointer's own colour; null keeps the shape's (dark or white).</param>
/// <param name="Focus">Each click darkens the picture a moment, all but a circle round it.</param>
/// <param name="Edge">How wide the contrasting edge is, times the usual (0 to <see cref="MaxEdge"/>); 0 draws none.</param>
internal sealed record CursorStyle(bool Visible, CursorShape Shape, double Size, double Smoothing, double Sway, ClickEffect Click, bool Bounce,
    ClickTint Tint = ClickTint.Blue, bool HideWhenIdle = false, bool Halo = false, ClickTint? Fill = null, double Edge = 1, bool Focus = false)
{
    public const double MaxEdge = 2;

    public const double MinSize = 1;
    public const double MaxSize = 3;

    public static CursorStyle Default { get; } = new(true, CursorShape.DarkArrow, 2, 0.5, 0.3, ClickEffect.Ripple, true);

    /// <summary>The same style with its values brought inside what is offered (a hand-edited settings file).</summary>
    public CursorStyle Tidied() => this with
    {
        Shape = Enum.IsDefined(Shape) ? Shape : Default.Shape,
        Size = Math.Round(Math.Clamp(double.IsFinite(Size) ? Size : Default.Size, MinSize, MaxSize), 2),
        Smoothing = Math.Clamp(double.IsFinite(Smoothing) ? Smoothing : Default.Smoothing, 0, 1),
        Sway = Math.Clamp(double.IsFinite(Sway) ? Sway : Default.Sway, 0, 1),
        Click = Enum.IsDefined(Click) ? Click : Default.Click,
        Tint = Enum.IsDefined(Tint) ? Tint : Default.Tint,
        Fill = Fill is { } fill && !Enum.IsDefined(fill) ? null : Fill,
        Edge = Math.Round(Math.Clamp(double.IsFinite(Edge) ? Edge : Default.Edge, 0, MaxEdge), 2),
    };
}
