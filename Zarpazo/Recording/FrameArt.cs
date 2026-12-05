using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zarpazo.Recording;

/// <summary>
/// Zarpazo's own backgrounds, drawn as vectors for the size asked: the claw marks stay in their corners whatever the shape
/// of the video. Measures are those of a 1280x720 design; the same size always gives the same picture.
/// </summary>
internal static class FrameArt
{
    public const string Streaks = "art:estelas";
    public const string Tears = "art:rasgadura";

    public static bool IsArt(string? key) => Name(key) != null;

    public static string? Name(string? key) => key switch
    {
        Streaks => "Estelas",
        Tears => "Rasgadura",
        _ => null,
    };

    /// <summary>The picture of the background <paramref name="key"/>, which must be one of this class's. Needs a thread that can use WPF.</summary>
    public static BitmapSource Draw(string key, int width, int height)
    {
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            var canvas = new Size(width, height);
            if (key == Streaks)
            {
                DrawStreaks(context, canvas);
            }
            else
            {
                DrawTears(context, canvas);
            }
        }
        var picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        picture.Render(visual);
        picture.Freeze();
        return picture;
    }

    private static void DrawStreaks(DrawingContext context, Size canvas)
    {
        double unit = Math.Min(canvas.Width, canvas.Height) / 720;
        var random = new Random(7);
        context.DrawRectangle(Solid(0x12, 0x0D, 0x27), null, new Rect(canvas));

        // Thin trails flying out round the middle, kept to the edges: the recording covers the middle.
        Color[] colours = [Rgb(0x2A, 0x8C, 0x8C), Rgb(0x7B, 0x3F, 0xB0), Rgb(0xC0, 0x40, 0x6A), Rgb(0xE8, 0x84, 0x3C), Rgb(0x4B, 0x3A, 0x9E)];
        for (int i = 0; i < 90; i++)
        {
            double angle = random.NextDouble() * Math.PI * 2;
            double start = 0.75 + random.NextDouble() * 0.55;
            double length = 0.25 + random.NextDouble() * 0.45;
            double twist = 0.1 + random.NextDouble() * 0.25;
            Point At(double reach, double turn) => new(
                canvas.Width / 2 * (1 + Math.Cos(angle + turn) * reach),
                canvas.Height / 2 * (1 + Math.Sin(angle + turn) * reach));
            double thick = (random.Next(6) == 0 ? 4 + random.NextDouble() * 4 : 0.8 + random.NextDouble() * 2) * unit;
            var pen = new Pen(new SolidColorBrush(colours[random.Next(colours.Length)]) { Opacity = 0.45 + random.NextDouble() * 0.5 }, thick)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
            };
            context.DrawGeometry(null, pen, Curve(At(start, 0), At(start + length / 2, twist * 0.3), At(start + length, twist)));
        }

        // A few strokes placed by hand, the ones the design is recognised by: a bundle rushing into the top right claws and heavy ones elsewhere.
        Point Left(double x, double y) => new(x * unit, canvas.Height - (720 - y) * unit);
        Point Right(double x, double y) => new(canvas.Width - (1280 - x) * unit, y * unit);
        void Stroke(Color colour, double thick, Point from, Point control, Point to) => context.DrawGeometry(
            null, new Pen(new SolidColorBrush(colour) { Opacity = 0.85 }, thick * unit) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Curve(from, control, to));
        Stroke(colours[3], 7, Right(870, 125), Right(980, 35), Right(1130, -20));
        Stroke(colours[2], 9, Right(895, 100), Right(960, 55), Right(1040, 5));
        Stroke(colours[1], 3, Right(850, 130), Right(990, 20), Right(1100, -15));
        Stroke(colours[0], 3, Right(930, 118), Right(990, 70), Right(1060, 30));
        Stroke(colours[3], 2, Right(830, 66), Right(940, 55), Right(1060, -10));
        Stroke(colours[2], 8, Right(548, -10), Right(552, 55), Right(560, 95));
        Stroke(colours[1], 8, Left(28, 590), Left(95, 515), Left(180, 450));
        Stroke(colours[0], 7, Left(66, 687), Left(115, 692), Left(150, 718));
        Stroke(colours[4], 6, Left(225, 590), Left(330, 625), Left(405, 725));

        for (int i = 0; i < 70; i++)
        {
            var star = new Point(random.NextDouble() * canvas.Width, random.NextDouble() * canvas.Height);
            double size = (0.6 + random.NextDouble() * 1.6) * unit;
            context.DrawEllipse(new SolidColorBrush(Colors.White) { Opacity = 0.15 + random.NextDouble() * 0.4 }, null, star, size, size);
        }

        // Two swipes of three claws: out of the top right corner and out of the bottom left one.
        Point TopRight(double x, double y) => new(canvas.Width - (1280 - x) * unit, y * unit);
        Point BottomLeft(double x, double y) => new(x * unit, canvas.Height - (720 - y) * unit);
        Claw(context, TopRight(1190, 330), TopRight(1010, -30), 24 * unit, 26 * unit);
        Claw(context, TopRight(1258, 308), TopRight(1085, -30), 28 * unit, 22 * unit);
        Claw(context, TopRight(1305, 190), TopRight(1160, -30), 24 * unit, 14 * unit);
        Claw(context, BottomLeft(-12, 455), BottomLeft(235, 750), 24 * unit, 20 * unit);
        Claw(context, BottomLeft(36, 548), BottomLeft(190, 752), 17 * unit, 12 * unit);
    }

    // A curved wedge: a point at the tip, wide at the base.
    private static void Claw(DrawingContext context, Point tip, Point foot, double width, double bend)
    {
        Vector along = foot - tip;
        var across = new Vector(-along.Y, along.X);
        across.Normalize();
        Point middle = tip + along * 0.55;
        var shape = new StreamGeometry();
        using (StreamGeometryContext path = shape.Open())
        {
            path.BeginFigure(tip, isFilled: true, isClosed: true);
            path.QuadraticBezierTo(middle + across * (bend + width * 0.55), foot + across * (width / 2), true, true);
            path.LineTo(foot - across * (width / 2), true, true);
            path.QuadraticBezierTo(middle + across * (bend - width * 0.35), tip, true, true);
        }
        shape.Freeze();
        context.DrawGeometry(new LinearGradientBrush(Rgb(0xFF, 0xB2, 0x57), Rgb(0xFF, 0x4D, 0x6D), new Point(0.5, 0), new Point(0.5, 1)), null, shape);
    }

    private static void DrawTears(DrawingContext context, Size canvas)
    {
        double unit = Math.Min(canvas.Width, canvas.Height) / 720;
        var random = new Random(11);
        context.DrawRectangle(Solid(0xEE, 0xF0, 0xF6), null, new Rect(canvas));

        Point TopRight(double x, double y) => new(canvas.Width - (1280 - x) * unit, y * unit);
        Point BottomLeft(double x, double y) => new(x * unit, canvas.Height - (720 - y) * unit);

        // Contour lines, like a map's, in the two corners the tears leave free.
        var line = new Pen(Solid(0xC9, 0xCC, 0xD7), Math.Max(0.5, unit));
        foreach (Point centre in new[] { new Point(90 * unit, 75 * unit), new Point(canvas.Width - 85 * unit, canvas.Height - 60 * unit) })
        {
            double first = random.NextDouble() * Math.PI * 2, second = random.NextDouble() * Math.PI * 2;
            for (int ring = 0; ring < 15; ring++)
            {
                double radius = (28 + ring * 27) * unit;
                var points = new Point[40];
                for (int i = 0; i < points.Length; i++)
                {
                    double angle = i * Math.PI * 2 / points.Length;
                    double wobble = 1 + 0.13 * Math.Sin(angle * 3 + first + ring * 0.12) + 0.07 * Math.Sin(angle * 5 + second - ring * 0.09);
                    points[i] = centre + new Vector(Math.Cos(angle), Math.Sin(angle)) * radius * wobble;
                }
                context.DrawGeometry(null, line, Polygon(points));
            }
        }

        (Point From, Point To, double Width)[] tears =
        [
            (TopRight(1012, -15), TopRight(1198, 358), 40),
            (TopRight(1090, -15), TopRight(1268, 332), 46),
            (TopRight(1168, -15), TopRight(1305, 150), 40),
            (BottomLeft(-12, 422), BottomLeft(305, 745), 36),
            (BottomLeft(2, 468), BottomLeft(275, 765), 44),
            (BottomLeft(38, 531), BottomLeft(240, 750), 30),
        ];
        var fill = new LinearGradientBrush(
            new GradientStopCollection { new(Rgb(0xFF, 0xA8, 0x4C), 0), new(Rgb(0xFF, 0x3D, 0x74), 0.45), new(Rgb(0x74, 0x45, 0xF0), 1) },
            new Point(0.2, 0), new Point(0.8, 1));
        foreach ((Point from, Point to, double width) in tears)
        {
            StreamGeometry tear = Tear(from, to, width * unit, random);
            context.PushTransform(new TranslateTransform(4 * unit, 3 * unit));
            context.DrawGeometry(Solid(0xBC, 0xBF, 0xCB), null, tear);
            context.Pop();
            context.DrawGeometry(fill, new Pen(Brushes.White, 2.5 * unit), tear);
        }

        // Splinters flying off the tears.
        Color[] colours = [Rgb(0x6C, 0x4C, 0xF0), Rgb(0xFF, 0x8A, 0x3D), Rgb(0xFF, 0x3D, 0x74)];
        for (int i = 0; i < 60; i++)
        {
            (Point from, Point to, _) = tears[i % tears.Length];
            Vector along = to - from;
            var across = new Vector(-along.Y, along.X);
            across.Normalize();
            double side = (random.Next(2) == 0 ? -1 : 1) * (28 + random.NextDouble() * 45) * unit;
            Point centre = from + along * (0.1 + random.NextDouble() * 0.85) + across * side;
            double size = (2.5 + random.NextDouble() * 4.5) * unit, turn = random.NextDouble() * Math.PI * 2;
            Point Corner(double angle) => centre + new Vector(Math.Cos(angle), Math.Sin(angle)) * size;
            context.DrawGeometry(new SolidColorBrush(colours[random.Next(colours.Length)]), null, Polygon([Corner(turn), Corner(turn + 2.3), Corner(turn + 4.1)]));
        }
    }

    // A rip: pointed at both ends, widest past the middle, with ragged sides.
    private static StreamGeometry Tear(Point from, Point to, double width, Random random)
    {
        const int steps = 11;
        Vector along = to - from;
        var across = new Vector(-along.Y, along.X);
        across.Normalize();
        var points = new Point[steps * 2];
        for (int i = 0; i <= steps; i++)
        {
            double t = (double)i / steps;
            double half = width / 2 * Math.Sin(Math.PI * (0.12 * (1 - t) + t * (1 - 0.12 * (1 - t))));
            Point spine = from + along * t;
            bool end = i == 0 || i == steps;
            points[i] = spine + across * (end ? 0 : half * (0.65 + random.NextDouble() * 0.7));
            if (!end)
            {
                points[points.Length - i] = spine - across * (half * (0.65 + random.NextDouble() * 0.7));
            }
        }
        return Polygon(points);
    }

    private static StreamGeometry Polygon(Point[] points)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext path = geometry.Open())
        {
            path.BeginFigure(points[0], isFilled: true, isClosed: true);
            path.PolyLineTo(points[1..], true, false);
        }
        geometry.Freeze();
        return geometry;
    }

    private static StreamGeometry Curve(Point from, Point control, Point to)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext path = geometry.Open())
        {
            path.BeginFigure(from, isFilled: false, isClosed: false);
            path.QuadraticBezierTo(control, to, true, true);
        }
        geometry.Freeze();
        return geometry;
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

    private static SolidColorBrush Solid(byte r, byte g, byte b) => new(Rgb(r, g, b));
}
