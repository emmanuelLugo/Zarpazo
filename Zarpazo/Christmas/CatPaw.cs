using System.Windows;
using System.Windows.Media;

namespace Zarpazo.Christmas;

/// <summary>
/// A cartoon cat's arm reaching to the left, seen from the palm: orange tabby arm, white sock and glove, pink pads and claws.
/// Drawn around the origin in its own units (about 130 wide); the caller moves, turns and scales it.
/// </summary>
internal static class CatPaw
{
    private const double ArmHalfHeight = 38;

    private readonly record struct Toe(double X, double Y, double Radius, double DirX, double DirY);

    private static readonly Toe[] Toes = new[] { (-58.0, 20.0), (-21.0, 23.0), (21.0, 23.0), (58.0, 20.0) }
        .Select(t =>
        {
            double angle = t.Item1 * Math.PI / 180;
            return new Toe(-Math.Cos(angle) * 58, Math.Sin(angle) * 54, t.Item2, -Math.Cos(angle), Math.Sin(angle));
        })
        .ToArray();

    private static readonly Brush Arm = Vertical(0xF6B160, 0xF0A04A, 0xD98835);
    private static readonly Brush Stripe = Paint.Solid(0x964600, 100);
    private static readonly Brush Sock = Vertical(0xFFFFFF, 0xF4EFE7, 0xE8E1D6);
    private static readonly Brush Fur = FurBrush();
    private static readonly Pen Outline = Paint.Line(Paint.Solid(0xCDBFAE), 6);
    private static readonly Pen Seam = Paint.Line(Paint.Solid(0xCDBFAE), 2.5);
    private static readonly Brush PadFill = Paint.Solid(0xF2899F);
    private static readonly Pen PadEdge = Paint.Line(Paint.Solid(0xD96A85), 1.5);
    private static readonly Brush PadShine = Paint.Solid(0xFFFFFF, 115);
    private static readonly Brush ClawFill = Paint.Solid(0xFFFAF0);
    private static readonly Pen ClawEdge = Paint.Line(Paint.Solid(0xA89C8A), 1.2);
    private static readonly Brush ShadowFill = Paint.Solid(0x000000, 16);
    private static readonly Pen[] ShadowSpread = [Paint.Line(ShadowFill, 6), Paint.Line(ShadowFill, 14), Paint.Line(ShadowFill, 24), Paint.Line(ShadowFill, 36)];
    private static readonly Geometry SockShape = MakeSock();
    private static readonly Geometry[] HandShapes = MakeHand();

    /// <param name="armLength">How far the arm goes to the right of the paw, so it can reach the edge of the screen.</param>
    /// <param name="claw">0 with the claws in, 1 all the way out.</param>
    public static void Draw(DrawingContext dc, double armLength, double claw)
    {
        armLength = Math.Max(0, armLength); // while the paw is still far off the screen the arm has nothing to cover
        DrawShadow(dc, armLength);
        dc.DrawRectangle(Arm, null, new Rect(0, -ArmHalfHeight, armLength, ArmHalfHeight * 2));
        for (double x = 190; x < armLength; x += 60)
        {
            dc.DrawRectangle(Stripe, null, new Rect(x, -ArmHalfHeight, 14, ArmHalfHeight * 2));
        }
        dc.DrawGeometry(Sock, null, SockShape);

        // The outline first and the fur over it, so the seams between the toes and the palm do not show as lines.
        foreach (Geometry shape in HandShapes)
        {
            dc.DrawGeometry(null, Outline, shape);
        }
        foreach (Geometry shape in HandShapes)
        {
            dc.DrawGeometry(Fur, null, shape);
        }
        foreach (double degrees in new[] { -39.0, 0, 39 })
        {
            double a = degrees * Math.PI / 180;
            dc.DrawLine(Seam, new Point(-Math.Cos(a) * 50, Math.Sin(a) * 50), new Point(-Math.Cos(a) * 68, Math.Sin(a) * 68));
        }

        DrawPad(dc, 20, 0, 23, 27, 0);
        foreach (Toe toe in Toes)
        {
            DrawPad(dc, toe.X * .92 + 2, toe.Y * .92, 10, 8.5, Math.Atan2(toe.DirY, toe.DirX) * 180 / Math.PI);
        }

        if (claw > .02)
        {
            foreach (Toe toe in Toes)
            {
                DrawClaw(dc, toe, 6 + claw * 26);
            }
        }
    }

    // A soft shadow on the screen below the paw: the same shapes several times, each a little wider and fainter at the edge
    // (a blur effect cannot be used inside a drawing).
    private static void DrawShadow(DrawingContext dc, double armLength)
    {
        dc.PushTransform(new TranslateTransform(-8, 18));
        foreach (Pen spread in ShadowSpread)
        {
            dc.DrawRectangle(ShadowFill, spread, new Rect(0, -ArmHalfHeight, armLength, ArmHalfHeight * 2));
            foreach (Geometry shape in HandShapes)
            {
                dc.DrawGeometry(ShadowFill, spread, shape);
            }
        }
        dc.Pop();
    }

    private static void DrawPad(DrawingContext dc, double x, double y, double rx, double ry, double degrees)
    {
        dc.PushTransform(new RotateTransform(degrees, x, y));
        dc.DrawEllipse(PadFill, PadEdge, new Point(x, y), rx, ry);
        dc.DrawEllipse(PadShine, null, new Point(x - rx * .25, y - ry * .35), rx * .35, ry * .22);
        dc.Pop();
    }

    // The claws point at what the paw is hitting (to the left), not straight out of each toe.
    private static void DrawClaw(DrawingContext dc, Toe toe, double length)
    {
        double bx = toe.X + toe.DirX * toe.Radius * .8, by = toe.Y + toe.DirY * toe.Radius * .8;
        double dx = toe.DirX * .5 - .9, dy = toe.DirY * .5, norm = Math.Sqrt(dx * dx + dy * dy);
        dx /= norm;
        dy /= norm;
        double qx = -dy, qy = dx; // across the claw
        var tip = new Point(bx + dx * length + qx * 5, by + dy * length + qy * 5);
        var middle = new Point(bx + dx * length * .55, by + dy * length * .55);

        var shape = new StreamGeometry();
        using (StreamGeometryContext ctx = shape.Open())
        {
            ctx.BeginFigure(new Point(bx + qx * 5, by + qy * 5), true, true);
            ctx.QuadraticBezierTo(new Point(middle.X + qx * 7, middle.Y + qy * 7), tip, true, false);
            ctx.QuadraticBezierTo(new Point(middle.X - qx, middle.Y - qy), new Point(bx - qx * 5, by - qy * 5), true, false);
        }
        dc.DrawGeometry(ClawFill, ClawEdge, shape);
    }

    private static Brush Vertical(uint top, uint middle, uint bottom)
    {
        var brush = new LinearGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            StartPoint = new Point(0, -ArmHalfHeight),
            EndPoint = new Point(0, ArmHalfHeight),
        };
        brush.GradientStops.Add(new GradientStop(Paint.Solid(top).Color, 0));
        brush.GradientStops.Add(new GradientStop(Paint.Solid(middle).Color, .5));
        brush.GradientStops.Add(new GradientStop(Paint.Solid(bottom).Color, 1));
        brush.Freeze();
        return brush;
    }

    private static Brush FurBrush()
    {
        var brush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            GradientOrigin = new Point(-20, -15),
            Center = new Point(0, 0),
            RadiusX = 85,
            RadiusY = 85,
        };
        brush.GradientStops.Add(new GradientStop(Colors.White, 0));
        brush.GradientStops.Add(new GradientStop(Paint.Solid(0xECE5DA).Color, 1));
        brush.Freeze();
        return brush;
    }

    // The white sock over the wrist, with a ragged fur edge.
    private static Geometry MakeSock()
    {
        var shape = new StreamGeometry();
        using (StreamGeometryContext ctx = shape.Open())
        {
            ctx.BeginFigure(new Point(0, -ArmHalfHeight), true, true);
            ctx.LineTo(new Point(124, -ArmHalfHeight), true, false);
            for (int i = 0; i <= 4; i++)
            {
                ctx.LineTo(new Point(124 + (i % 2 == 0 ? 18 : 0), -ArmHalfHeight + i * 19), true, false);
            }
            ctx.LineTo(new Point(0, ArmHalfHeight), true, false);
        }
        shape.Freeze();
        return shape;
    }

    private static Geometry[] MakeHand()
    {
        var shapes = new List<Geometry> { new EllipseGeometry(new Point(0, 0), 64, 56) };
        shapes.AddRange(Toes.Select(t => new EllipseGeometry(new Point(t.X, t.Y), t.Radius, t.Radius)));
        foreach (Geometry shape in shapes)
        {
            shape.Freeze();
        }
        return [.. shapes];
    }
}
