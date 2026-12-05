namespace Zarpazo.Recording;

/// <summary>A shortcut or special key pressed during a recording.</summary>
/// <param name="TimeMs">When, on the recording's clock.</param>
/// <param name="Label">What is shown for it (see <see cref="KeyLabels"/>).</param>
internal sealed record KeyPress(long TimeMs, string Label);
