namespace Zarpazo.Recording;

/// <summary>What the pointer drawn on an edited video looks like.</summary>
internal enum CursorShape
{
    /// <summary>A dark arrow with a white edge, which stands out on light windows.</summary>
    DarkArrow,

    /// <summary>A white arrow with a dark edge, like Windows' own.</summary>
    LightArrow,

    /// <summary>A round dot, for when the arrow would distract.</summary>
    Dot,

    /// <summary>A slanted arrow with no tail, like a map's pointer: dark with a white edge.</summary>
    ModernArrow,

    /// <summary>A hollow ring round the point that clicks, which leaves what is under it in sight.</summary>
    Ring,

    /// <summary>A swept, sharp arrow with a neon edge that runs through the rainbow as the video plays, and a glow of it.</summary>
    Gamer,
}
