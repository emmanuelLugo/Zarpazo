using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Zarpazo.Recording;

/// <summary>
/// Draws the shortcuts pressed onto the pictures of a video being saved, after the zoom and the frame: they keep their size
/// and their place at the bottom however close the camera is, and a video can be saved without them.
/// </summary>
internal sealed class KeyLayer
{
    private readonly IReadOnlyList<KeyPress> _presses;
    private readonly IReadOnlyList<VideoSegment> _segments;

    private KeyLayer(IReadOnlyList<KeyPress> presses, IReadOnlyList<VideoSegment> segments)
    {
        _presses = presses;
        _segments = segments;
    }

    /// <summary>The shortcuts to draw on a video; null when there are none: not recorded, none pressed, or hidden.</summary>
    /// <param name="segments">The pieces of the original the video is made of, in order: the presses are on the original's clock.</param>
    public static KeyLayer? For(CursorTrack? track, bool hidden, IReadOnlyList<VideoSegment> segments) =>
        !hidden && track?.Keys is { Count: > 0 } presses && segments.Count > 0 ? new KeyLayer(presses, segments) : null;

    /// <summary>Draws onto one picture of the edited video.</summary>
    /// <param name="picture">BGRA, <paramref name="width"/> by <paramref name="height"/>, the zoom and the frame already applied.</param>
    /// <param name="seconds">The picture's time in the edited video.</param>
    public void Draw(byte[] picture, int width, int height, double seconds)
    {
        IReadOnlyList<(string Label, int Count)> shown =
            KeyTracker.Shown(_presses, (long)Math.Round(CursorLayer.ToOriginal(_segments, seconds) * 1000));
        if (shown.Count == 0)
        {
            return;
        }

        GCHandle pin = GCHandle.Alloc(picture, GCHandleType.Pinned);
        try
        {
            using var bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject());
            using Graphics graphics = Graphics.FromImage(bitmap);
            KeyPainter.Draw(graphics, new Size(width, height), shown);
        }
        finally
        {
            pin.Free();
        }
    }
}
