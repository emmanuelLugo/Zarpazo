using System.Windows;
using System.Windows.Media;

namespace Zarpazo.Recording;

/// <summary>
/// The drawings of the pointer and of the clicks, in units of one pixel of a pointer on a screen at 100 %, with the tip (the
/// point that clicks) at (0, 0). The saved video and the editor's preview both draw from here, so they look the same.
/// </summary>
internal static class CursorArt
{
    /// <summary>The arrow's outline, from the tip down the left side, round the tail and back.</summary>
    public static readonly Point[] Arrow =
    [
        new(0, 0), new(0, 17.2), new(4.3, 13.3), new(6.9, 19.3), new(9.7, 18.1), new(7.1, 12.2), new(12.4, 12.2),
    ];

    // The other pointers Windows changes to, each with the point that clicks at (0, 0): the finger's tip, or the middle.
    private static readonly Point[] Hand =
    [
        new(-1.5, 0.7), new(-0.6, 0), new(0.6, 0), new(1.5, 0.7), new(1.8, 7.8), new(2.6, 6.9), new(3.9, 6.9), new(4.6, 8.2),
        new(5.4, 7.5), new(6.7, 7.6), new(7.4, 9), new(8.2, 8.5), new(9.4, 8.8), new(10, 10.2), new(10, 13.6), new(8.8, 17),
        new(8.4, 19.4), new(1, 19.4), new(-1.4, 16.2), new(-4.8, 11.9), new(-4.5, 10.5), new(-3.1, 10.2), new(-1.7, 11.5),
    ];

    private static readonly Point[] TextBeam =
    [
        new(-4, -9), new(-1.2, -9), new(0, -8.2), new(1.2, -9), new(4, -9), new(4, -7.4), new(0.9, -7.4), new(0.9, 7.4),
        new(4, 7.4), new(4, 9), new(1.2, 9), new(0, 8.2), new(-1.2, 9), new(-4, 9), new(-4, 7.4), new(-0.9, 7.4),
        new(-0.9, -7.4), new(-4, -7.4),
    ];

    private static readonly Point[] DoubleArrow =
    [
        new(-9.5, 0), new(-4.5, -4.8), new(-4.5, -1.4), new(4.5, -1.4), new(4.5, -4.8), new(9.5, 0), new(4.5, 4.8),
        new(4.5, 1.4), new(-4.5, 1.4), new(-4.5, 4.8),
    ];

    private static readonly Point[] FourArrows =
    [
        new(0, -10), new(4, -6), new(1.3, -6), new(1.3, -1.3), new(6, -1.3), new(6, -4), new(10, 0), new(6, 4), new(6, 1.3),
        new(1.3, 1.3), new(1.3, 6), new(4, 6), new(0, 10), new(-4, 6), new(-1.3, 6), new(-1.3, 1.3), new(-6, 1.3), new(-6, 4),
        new(-10, 0), new(-6, -4), new(-6, -1.3), new(-1.3, -1.3), new(-1.3, -6), new(-4, -6),
    ];

    private static readonly Point[] VerticalArrow = Turned(DoubleArrow, 90);
    private static readonly Point[] DownArrow = Turned(DoubleArrow, 45);
    private static readonly Point[] UpArrow = Turned(DoubleArrow, -45);

    /// <summary>The modern arrow: slanted, with a notch instead of a tail.</summary>
    public static readonly Point[] ModernArrow = [new(0, 0), new(6, 17), new(8.5, 10.5), new(15, 8)];

    /// <summary>The gamer arrow: swept back like a wing, its tail split in two points.</summary>
    public static readonly Point[] GamerArrow = [new(0, 0), new(1.2, 19), new(5.4, 14.2), new(11, 18.4), new(8.6, 11.6), new(14.6, 9.6)];

    /// <summary>How long the gamer edge takes to go once round the rainbow.</summary>
    public const double HueTurnSeconds = 3;

    /// <summary>The gamer edge's colours run across the pointer from its tip to here.</summary>
    public static readonly Point RainbowEnd = new(12, 20);

    /// <summary>How far the gamer glow reaches past the edge.</summary>
    public const double GlowWidth = 4;

    private static readonly Color GamerInk = Color.FromRgb(0x0E, 0x0E, 0x14);

    /// <summary>Where the rainbow is at a moment of the recording, in degrees.</summary>
    public static double HueAt(double seconds) => ((seconds / HueTurnSeconds * 360) % 360 + 360) % 360;

    /// <summary>A bright colour of the rainbow: 0 red, 120 green, 240 blue.</summary>
    public static Color HueColor(double hue)
    {
        hue = ((hue % 360) + 360) % 360;
        double x = 1 - Math.Abs(hue / 60 % 2 - 1);
        (double r, double g, double b) = (int)(hue / 60) switch
        {
            0 => (1d, x, 0d),
            1 => (x, 1d, 0d),
            2 => (0d, 1d, x),
            3 => (0d, x, 1d),
            4 => (x, 0d, 1d),
            _ => (1d, 0d, x),
        };
        return Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
    }

    /// <summary>The gamer edge's three colours at a moment, a third of the rainbow apart, from the tip to the tail.</summary>
    public static Color[] Rainbow(double seconds)
    {
        double hue = HueAt(seconds);
        return [HueColor(hue), HueColor(hue + 120), HueColor(hue + 240)];
    }

    /// <summary>The colour of the clicks and the halo: the one chosen, or the gamer rainbow's at that moment.</summary>
    public static Color EffectColor(CursorStyle style, double seconds) =>
        style.Shape == CursorShape.Gamer ? HueColor(HueAt(seconds)) : TintColor(style.Tint);

    /// <summary>The ring's outer and inner radius.</summary>
    public const double RingRadius = 8;
    public const double RingHole = 5;

    /// <summary>Round shapes stay the same however the pointer is: they neither lean nor change to a hand or a text beam.</summary>
    public static bool IsRound(CursorShape shape) => shape is CursorShape.Dot or CursorShape.Ring;

    /// <summary>The outline of one of Windows' pointers, as an arrow style draws it.</summary>
    public static Point[] Outline(CursorShape shape, CursorKind kind) => kind switch
    {
        CursorKind.Arrow when shape == CursorShape.ModernArrow => ModernArrow,
        CursorKind.Arrow when shape == CursorShape.Gamer => GamerArrow,
        CursorKind.Hand => Hand,
        CursorKind.Text => TextBeam,
        CursorKind.ResizeHorizontal => DoubleArrow,
        CursorKind.ResizeVertical => VerticalArrow,
        CursorKind.ResizeDiagonalDown => DownArrow,
        CursorKind.ResizeDiagonalUp => UpArrow,
        CursorKind.Move => FourArrows,
        _ => Arrow,
    };

    private static Point[] Turned(Point[] points, double degrees)
    {
        var turn = System.Windows.Media.Matrix.Identity;
        turn.Rotate(degrees);
        return points.Select(turn.Transform).ToArray();
    }

    /// <summary>How wide the contrasting edge round the arrow and the dot is.</summary>
    public const double EdgeWidth = 1.6;

    public const double DotRadius = 6.5;

    /// <summary>The ring of a click grows from this radius to <see cref="RippleEndRadius"/>.</summary>
    public const double RippleStartRadius = 7;
    public const double RippleEndRadius = 30;
    public const double RippleWidth = 2.6;

    public const double PulseStartRadius = 6;
    public const double PulseEndRadius = 26;

    /// <summary>The spark's rays: how many, how far out they go, and where each starts, as a share of how far it reaches.</summary>
    public const int SparkRays = 8;
    public const double SparkStartRadius = 8;
    public const double SparkEndRadius = 24;
    public const double RayStartShare = 0.55;

    /// <summary>The focus round a click: the clear circle, the soft band round it, and how dark the rest gets at most.</summary>
    public const double FocusRadius = 40;
    public const double FocusFeather = 14;
    public const double FocusDim = 0.5;

    /// <summary>How far along the first ring of a double ripple the second one starts.</summary>
    public const double EchoDelay = 0.3;

    /// <summary>Where each ray of a shape starts and ends, round its centre, in the same units.</summary>
    public static IEnumerable<(Point From, Point To)> Rays(ClickShape shape)
    {
        for (int i = 0; i < shape.Rays; i++)
        {
            double angle = 2 * Math.PI * i / shape.Rays, dx = Math.Cos(angle), dy = Math.Sin(angle);
            double inner = shape.Radius * RayStartShare;
            yield return (new Point(dx * inner, dy * inner), new Point(dx * shape.Radius, dy * shape.Radius));
        }
    }

    /// <summary>The shadow under the pointer: how far down it falls and how dark it is.</summary>
    public const double ShadowDrop = 1.6;
    public const byte ShadowAlpha = 0x55;

    /// <summary>The ring a right click adds inside its effect, as a share of the effect's radius.</summary>
    public const double SecondaryRingShare = 0.55;

    public const double HaloRadius = 22;
    public const double HaloOpacity = 0.35;
    public const double HoldRadius = 15;

    /// <summary>The circles that go with the pointer, centred on its tip: the halo, and the ring of a button held down.</summary>
    public static IEnumerable<ClickShape> PointerShapes(CursorStyle style, CursorPose pose)
    {
        if (style.Halo)
        {
            yield return new ClickShape(HaloRadius, 0, HaloOpacity * pose.Opacity);
        }
        if (pose.Held > 0)
        {
            yield return new ClickShape(HoldRadius, RippleWidth, pose.Held);
        }
    }

    /// <summary>The colours offered for the click effects and the halo: bright ones, that show on dark and light windows alike.</summary>
    public static Color TintColor(ClickTint tint) => tint switch
    {
        ClickTint.Red => Color.FromRgb(0xFF, 0x4D, 0x4D),
        ClickTint.Yellow => Color.FromRgb(0xFF, 0xC8, 0x3D),
        ClickTint.Green => Color.FromRgb(0x3D, 0xD6, 0x8C),
        ClickTint.White => Colors.White,
        _ => Color.FromRgb(0x4F, 0x9D, 0xFF),
    };

    /// <summary>The circles that make up a click's effect at this point of it.</summary>
    public static IEnumerable<ClickShape> ClickShapes(ClickEffect effect, ClickMark click)
    {
        double growth = ClickGrowth(click.Progress), opacity = ClickOpacity(click.Progress);
        bool pulse = effect == ClickEffect.Pulse;
        double start = pulse ? PulseStartRadius : RippleStartRadius, end = pulse ? PulseEndRadius : RippleEndRadius;
        if (effect == ClickEffect.Sparks)
        {
            (start, end) = (SparkStartRadius, SparkEndRadius);
        }
        double radius = start + (end - start) * growth;
        yield return effect == ClickEffect.Sparks ? new ClickShape(radius, RippleWidth, opacity, SparkRays)
            : new ClickShape(radius, pulse ? 0 : RippleWidth, pulse ? opacity * 0.45 : opacity);
        double echo = (click.Progress - EchoDelay) / (1 - EchoDelay);
        if (effect == ClickEffect.DoubleRipple && echo > 0)
        {
            yield return new ClickShape(start + (end - start) * ClickGrowth(echo), RippleWidth, ClickOpacity(echo));
        }
        if (click.Secondary)
        {
            yield return new ClickShape(radius * SecondaryRingShare, RippleWidth, opacity);
        }
    }

    private static readonly Color Ink = Color.FromRgb(0x14, 0x14, 0x16);

    /// <summary>The pointer's colours: the shape's own, or the colour chosen with an edge that stands out from it.</summary>
    public static (Color Fill, Color Edge) Paint(CursorShape shape, ClickTint? fill) => fill switch
    {
        null => Paint(shape),
        ClickTint.White or ClickTint.Yellow => (TintColor(fill.Value), Ink),
        _ => (TintColor(fill.Value), Colors.White),
    };

    public static (Color Fill, Color Edge) Paint(CursorShape shape) => shape switch
    {
        CursorShape.LightArrow => (Colors.White, Ink),
        CursorShape.Dot or CursorShape.Ring => (Colors.White, Color.FromArgb(0xB0, 0x14, 0x14, 0x16)),
        CursorShape.Gamer => (GamerInk, Colors.White), // its edge is the rainbow (see Rainbow)
        _ => (Ink, Colors.White),
    };

    /// <summary>How opaque a click's effect is as it goes (0 to 1 along it): it starts strong and fades out.</summary>
    public static double ClickOpacity(double progress) => Math.Pow(1 - Math.Clamp(progress, 0, 1), 1.5);

    /// <summary>How far a click's effect has grown (0 to 1 along it): quick at first, slowing down.</summary>
    public static double ClickGrowth(double progress) => ZoomEasing.Out(Math.Clamp(progress, 0, 1));

    /// <summary>The shape as a WPF geometry, in the same units, for the editor's preview.</summary>
    public static Geometry Geometry(CursorShape shape, CursorKind kind = CursorKind.Arrow)
    {
        if (shape == CursorShape.Dot)
        {
            return new EllipseGeometry(new Point(0, 0), DotRadius, DotRadius);
        }
        if (shape == CursorShape.Ring)
        {
            var ring = new GeometryGroup
            {
                FillRule = FillRule.EvenOdd,
                Children = { new EllipseGeometry(new Point(0, 0), RingRadius, RingRadius), new EllipseGeometry(new Point(0, 0), RingHole, RingHole) },
            };
            ring.Freeze();
            return ring;
        }

        Point[] outline = Outline(shape, kind);
        var figure = new PathFigure { StartPoint = outline[0], IsClosed = true, IsFilled = true };
        figure.Segments.Add(new PolyLineSegment(outline[1..], isStroked: true));
        var geometry = new PathGeometry([figure]);
        geometry.Freeze();
        return geometry;
    }
}
