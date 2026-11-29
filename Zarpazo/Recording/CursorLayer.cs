using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using MediaColor = System.Windows.Media.Color;

namespace Zarpazo.Recording;

/// <summary>
/// Draws the pointer and the clicks onto the pictures of a video being saved, after the zoom and the frame: drawn at the
/// final size rather than stretched with the picture, the pointer stays sharp however close the camera is.
/// </summary>
internal sealed class CursorLayer
{
    private const double ReachUnits = 28;

    private readonly CursorMotion _motion;
    private readonly CursorStyle _style;
    private readonly double _pointerScale;
    private readonly IReadOnlyList<VideoSegment> _segments;
    private readonly CropArea? _crop;

    private CursorLayer(CursorMotion motion, CursorStyle style, double pointerScale, IReadOnlyList<VideoSegment> segments, CropArea? crop)
    {
        _motion = motion;
        _style = style;
        _pointerScale = pointerScale;
        _segments = segments;
        _crop = crop is { IsWhole: false } ? crop : null;
    }

    /// <summary>
    /// The pointer to draw on a video; null when there is none to draw: no track, a recording that has the pointer in its
    /// pictures already, or the pointer switched off.
    /// </summary>
    /// <param name="segments">The pieces of the original the video is made of, in order: the track is on the original's clock.</param>
    /// <param name="crop">The part of the recording the video keeps: the pointer and the clicks outside it are not drawn.</param>
    public static CursorLayer? For(CursorTrack? track, CursorStyle? style, IReadOnlyList<VideoSegment> segments, CropArea? crop = null) =>
        track is { PointerInPicture: false } && style is { Visible: true } && segments.Count > 0
            ? new CursorLayer(new CursorMotion(track, style), style, track.PointerScale > 0 ? track.PointerScale : 1, segments, crop)
            : null;

    /// <summary>
    /// A point of the recording (shares of it) as shares of the picture the video shows (the crop); null when it was cut away,
    /// so it is not drawn.
    /// </summary>
    public static (double X, double Y)? Shown(double x, double y, CropArea? crop)
    {
        if (crop is not { IsWhole: false } area)
        {
            return (x, y);
        }
        (double cx, double cy) = area.ToCrop(x, y);
        return CropArea.Shows(cx, cy) ? (cx, cy) : null;
    }

    /// <summary>The moment of the original shown at <paramref name="seconds"/> of the edited video.</summary>
    public static double ToOriginal(IReadOnlyList<VideoSegment> segments, double seconds)
    {
        double start = 0;
        foreach (VideoSegment segment in segments)
        {
            if (seconds < start + segment.PlayLength)
            {
                return segment.ToOriginal(seconds - start);
            }
            start += segment.PlayLength;
        }
        return segments.Count > 0 ? segments[^1].End : seconds;
    }

    /// <summary>
    /// How many pixels of the picture one unit of <see cref="CursorArt"/> takes: a pixel of the pointer on screen, grown by
    /// the size chosen and the zoom, shrunk with the recording inside a frame.
    /// </summary>
    public static double Unit(CursorStyle style, double pointerScale, ZoomView view, FrameLayout? layout) =>
        style.Size * pointerScale * view.Scale * (layout?.ContentScale ?? 1);

    /// <summary>Where a point of the recording (shares of it, or of its crop) shows in a picture of <paramref name="width"/> by <paramref name="height"/>.</summary>
    public static (double X, double Y) ToPicture(double x, double y, ZoomView view, FrameLayout? layout, double width, double height)
    {
        (double sx, double sy) = layout is { } frame ? frame.ToScene(x, y) : (x, y);
        return ((sx - view.X) / view.Width * width, (sy - view.Y) / view.Height * height);
    }

    /// <summary>Draws onto one picture of the edited video.</summary>
    /// <param name="picture">BGRA, <paramref name="width"/> by <paramref name="height"/>, the zoom and the frame already applied.</param>
    /// <param name="seconds">The picture's time in the edited video.</param>
    /// <param name="view">What the camera showed in it, in shares of the scene (of the recording, without a frame).</param>
    /// <param name="layout">Where the recording sits in its frame; null without one.</param>
    /// <param name="shutter">What the camera showed as the pointer's shutter opened and closed (see
    /// <see cref="MotionBlur.PointerShutterSeconds"/>), to smear a pointer that moves fast on the screen; null draws it sharp.</param>
    public void Draw(byte[] picture, int width, int height, double seconds, ZoomView view, FrameLayout? layout,
        (ZoomView Open, ZoomView Close)? shutter = null)
    {
        double original = ToOriginal(_segments, seconds);
        CursorPose? pose = _motion.PoseAt(original);
        IReadOnlyList<ClickMark> clicks = _motion.ClicksAt(original);
        (double X, double Y, double Strength)? focus = _motion.FocusAt(original);
        if (pose == null && clicks.Count == 0 && focus == null)
        {
            return;
        }

        double unit = Unit(_style, _pointerScale, view, layout);
        PointF? At(double x, double y, ZoomView seen)
        {
            if (Shown(x, y, _crop) is not { } shown)
            {
                return null;
            }
            (double px, double py) = ToPicture(shown.X, shown.Y, seen, layout, width, height);
            return new PointF((float)px, (float)py);
        }

        // Where the tip was on the screen as the shutter opened or closed: the pointer's own move and the camera's together.
        PointF? Then(double half, ZoomView seen) =>
            _motion.PoseAt(ToOriginal(_segments, seconds + half)) is { } was ? At(was.X, was.Y, seen) : null;

        PointF? tip = pose is { } shownPose ? At(shownPose.X, shownPose.Y, view) : null;
        PointF? open = null, close = null;
        int smear = 1;
        if (shutter is { } camera && tip != null)
        {
            open = Then(-MotionBlur.PointerShutterSeconds / 2, camera.Open);
            close = Then(MotionBlur.PointerShutterSeconds / 2, camera.Close);
            if (open is { } a && close is { } b)
            {
                smear = MotionBlur.Samples(Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y)));
            }
        }

        if (focus is { } spot && At(spot.X, spot.Y, view) is { } centre) // first: under everything else
        {
            DrawFocus(picture, width, height, centre, spot.Strength, unit);
        }

        GCHandle pin = GCHandle.Alloc(picture, GCHandleType.Pinned);
        try
        {
            using var bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppRgb, pin.AddrOfPinnedObject());
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

            if (tip is { } under)
            {
                DrawShapes(graphics, under, CursorArt.PointerShapes(_style, pose!.Value), unit, original);
            }
            foreach (ClickMark click in clicks)
            {
                if (At(click.X, click.Y, view) is { } at)
                {
                    DrawShapes(graphics, at, CursorArt.ClickShapes(_style.Click, click), unit, original);
                }
            }
            if (tip is { } point && smear == 1)
            {
                DrawPointer(graphics, point, pose!.Value, unit, original);
            }
        }
        finally
        {
            pin.Free();
        }

        if (smear > 1) // over the rest, once GDI+ has let go of the picture
        {
            DrawSmearedPointer(picture, width, height, tip!.Value, open!.Value, close!.Value, pose!.Value, unit, smear, original);
        }
    }

    // The pointer drawn once on its own, then laid along its move.
    private void DrawSmearedPointer(byte[] picture, int width, int height, PointF tip, PointF open, PointF close, CursorPose pose, double unit, int samples, double seconds)
    {
        int reach = (int)Math.Ceiling(ReachUnits * unit) + 2; // from the tip to the furthest the drawing goes, shadow included
        int size = reach * 2;
        int left = (int)Math.Floor(tip.X) - reach, top = (int)Math.Floor(tip.Y) - reach;
        var sprite = new byte[size * size * 4];
        GCHandle pin = GCHandle.Alloc(sprite, GCHandleType.Pinned);
        try
        {
            using var bitmap = new Bitmap(size, size, size * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            DrawPointer(graphics, new PointF(tip.X - left, tip.Y - top), pose, unit, seconds);
        }
        finally
        {
            pin.Free();
        }
        MotionBlur.Sprite(picture, width, height, sprite, size, left, top, (open.X - tip.X, open.Y - tip.Y), (close.X - tip.X, close.Y - tip.Y), samples);
    }

    // Everything darkened but a circle round the click, with a soft edge between. Done on the bytes, a row per thread: a GDI+
    // gradient over a whole 1080p picture took about 50 ms a picture.
    private static void DrawFocus(byte[] picture, int width, int height, PointF centre, double strength, double unit)
    {
        double inner = CursorArt.FocusRadius * unit, outer = inner + CursorArt.FocusFeather * unit;
        double dim = CursorArt.FocusDim * strength;
        uint far = (uint)Math.Round(256 * (1 - dim)); // what is kept of each colour outside the circle, in 256ths
        const int Band = 32; // rows per task

        Parallel.For(0, (height + Band - 1) / Band, band =>
        {
            Span<uint> pixels = MemoryMarshal.Cast<byte, uint>(picture.AsSpan());
            for (int y = band * Band, last = Math.Min(height, y + Band); y < last; y++)
            {
                Span<uint> row = pixels.Slice(y * width, width);
                double dy = y + 0.5 - centre.Y;
                // Only the stretch of the row inside the circle needs its distance worked out.
                double half = Math.Abs(dy) < outer ? Math.Sqrt(outer * outer - dy * dy) : -1;
                int from = half < 0 ? width : Math.Clamp((int)Math.Floor(centre.X - half), 0, width);
                int to = half < 0 ? width : Math.Clamp((int)Math.Ceiling(centre.X + half), from, width);
                Scale(row[..from], far);
                Scale(row[to..], far);
                for (int x = from; x < to; x++)
                {
                    double dx = x + 0.5 - centre.X;
                    double share = Math.Clamp((Math.Sqrt(dx * dx + dy * dy) - inner) / (outer - inner), 0, 1);
                    Scale(row.Slice(x, 1), (uint)Math.Round(256 * (1 - dim * share)));
                }
            }
        });

        // Blue and red together, then green, each times keep / 256; the fourth byte left as it is.
        // Several pixels at once (SIMD) and the few left over one by one.
        static void Scale(Span<uint> pixels, uint keep)
        {
            Vector<uint> redBlue = new(0x00FF00FF), green = new(0x0000FF00), fourth = new(0xFF000000), times = new(keep);
            Span<Vector<uint>> packs = MemoryMarshal.Cast<uint, Vector<uint>>(pixels);
            foreach (ref Vector<uint> pack in packs)
            {
                pack = (pack & fourth)
                    | (Vector.ShiftRightLogical((pack & redBlue) * times, 8) & redBlue)
                    | (Vector.ShiftRightLogical((pack & green) * times, 8) & green);
            }
            foreach (ref uint pixel in pixels[(packs.Length * Vector<uint>.Count)..])
            {
                pixel = (pixel & 0xFF000000) | (((pixel & 0x00FF00FF) * keep >> 8) & 0x00FF00FF) | (((pixel & 0x0000FF00) * keep >> 8) & 0x0000FF00);
            }
        }
    }

    // seconds: the moment of the original, which sets the gamer rainbow's colour.
    private void DrawShapes(Graphics graphics, PointF at, IEnumerable<ClickShape> shapes, double unit, double seconds)
    {
        MediaColor color = CursorArt.EffectColor(_style, seconds);
        foreach (ClickShape shape in shapes)
        {
            float radius = (float)(shape.Radius * unit);
            Color paint = ToDrawing(color, shape.Opacity * 255);
            if (shape.Rays > 0)
            {
                using var ray = new Pen(paint, (float)(shape.Width * unit)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                foreach ((System.Windows.Point from, System.Windows.Point to) in CursorArt.Rays(shape))
                {
                    graphics.DrawLine(ray, at.X + (float)(from.X * unit), at.Y + (float)(from.Y * unit), at.X + (float)(to.X * unit), at.Y + (float)(to.Y * unit));
                }
            }
            else if (shape.Width == 0)
            {
                using var fill = new SolidBrush(paint);
                graphics.FillEllipse(fill, at.X - radius, at.Y - radius, radius * 2, radius * 2);
            }
            else
            {
                using var pen = new Pen(paint, (float)(shape.Width * unit));
                graphics.DrawEllipse(pen, at.X - radius, at.Y - radius, radius * 2, radius * 2);
            }
        }
    }

    private void DrawPointer(Graphics graphics, PointF tip, CursorPose pose, double unit, double seconds)
    {
        float scale = (float)(unit * pose.Scale);
        using var path = new GraphicsPath();
        if (_style.Shape == CursorShape.Dot)
        {
            path.AddEllipse((float)-CursorArt.DotRadius, (float)-CursorArt.DotRadius, (float)CursorArt.DotRadius * 2, (float)CursorArt.DotRadius * 2);
        }
        else if (_style.Shape == CursorShape.Ring)
        {
            // Two circles: the path's alternate fill leaves the inner one empty.
            path.AddEllipse((float)-CursorArt.RingRadius, (float)-CursorArt.RingRadius, (float)CursorArt.RingRadius * 2, (float)CursorArt.RingRadius * 2);
            path.AddEllipse((float)-CursorArt.RingHole, (float)-CursorArt.RingHole, (float)CursorArt.RingHole * 2, (float)CursorArt.RingHole * 2);
        }
        else
        {
            path.AddPolygon(CursorArt.Outline(_style.Shape, pose.Kind).Select(point => new PointF((float)point.X, (float)point.Y)).ToArray());
        }

        GraphicsState state = graphics.Save();
        graphics.TranslateTransform(tip.X, tip.Y);
        graphics.RotateTransform((float)pose.Angle);
        graphics.ScaleTransform(scale, scale);

        (MediaColor fill, MediaColor edge) = CursorArt.Paint(_style.Shape, _style.Fill);
        bool gamer = _style.Shape == CursorShape.Gamer;
        float edgeWidth = (float)(CursorArt.EdgeWidth * 2 * _style.Edge);
        if (gamer)
        {
            // A neon glow instead of a shadow: the rainbow edge again, wider and fainter, twice.
            foreach ((double reach, double alpha) in new[] { (CursorArt.GlowWidth * 2, 40.0), (CursorArt.GlowWidth, 80.0) })
            {
                using Brush glowBrush = Rainbow(seconds, alpha * pose.Opacity);
                using var glow = new Pen(glowBrush, edgeWidth + (float)reach) { LineJoin = LineJoin.Round };
                graphics.DrawPath(glow, path);
            }
        }
        // A soft shadow: the shape a little lower, twice, the second wider and fainter.
        else using (var shadow = new SolidBrush(Color.FromArgb((int)(CursorArt.ShadowAlpha / 2 * pose.Opacity), 0, 0, 0)))
        using (var blur = new Pen(Color.FromArgb((int)(CursorArt.ShadowAlpha / 3 * pose.Opacity), 0, 0, 0), (float)(CursorArt.EdgeWidth * 2.5)) { LineJoin = LineJoin.Round })
        {
            GraphicsState flat = graphics.Save();
            graphics.TranslateTransform(0, (float)CursorArt.ShadowDrop);
            graphics.DrawPath(blur, path);
            graphics.FillPath(shadow, path);
            graphics.Restore(flat);
        }

        using (Brush edgeBrush = gamer ? Rainbow(seconds, 255 * pose.Opacity) : new SolidBrush(ToDrawing(edge, edge.A * pose.Opacity)))
        using (var edgePen = new Pen(edgeBrush, edgeWidth) { LineJoin = LineJoin.Round })
        using (var fillBrush = new SolidBrush(ToDrawing(fill, fill.A * pose.Opacity)))
        {
            // The edge is drawn twice as wide and the fill over it, so the edge shows only outside the shape.
            if (_style.Edge > 0)
            {
                graphics.DrawPath(edgePen, path);
            }
            graphics.FillPath(fillBrush, path);
        }
        graphics.Restore(state);
    }

    // The gamer edge's colours across the pointer at this moment; past its ends it runs back rather than jumping.
    private static LinearGradientBrush Rainbow(double seconds, double alpha)
    {
        Color[] colors = CursorArt.Rainbow(seconds).Select(color => ToDrawing(color, alpha)).ToArray();
        return new LinearGradientBrush(new PointF(0, 0), new PointF((float)CursorArt.RainbowEnd.X, (float)CursorArt.RainbowEnd.Y), colors[0], colors[2])
        {
            InterpolationColors = new ColorBlend { Colors = colors, Positions = [0, 0.5f, 1] },
            WrapMode = WrapMode.TileFlipXY,
        };
    }

    private static Color ToDrawing(MediaColor color, double alpha) =>
        Color.FromArgb((int)Math.Clamp(Math.Round(alpha), 0, 255), color.R, color.G, color.B);
}
