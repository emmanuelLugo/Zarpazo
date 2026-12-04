using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Zarpazo.Diagnostics;

namespace Zarpazo.Christmas;

/// <summary>
/// The animation: string lights along the top of the area that was captured, a bauble hanging from them, and a cat's paw that
/// swats it. It falls, bounces once on the taskbar and breaks. Everything is in physical pixels of the monitor, with the sizes
/// given for 100 % scaling multiplied by the monitor's scaling.
/// </summary>
internal sealed class ChristmasScene : FrameworkElement
{
    private const double PawEnters = 0.5;   // seconds
    private const double ImpactAt = 1.0;
    private const double FallsAt = ImpactAt + 0.2; // the lights come down
    private const double FallSeconds = 0.5;
    private const double MaxSeconds = 9;    // whatever happens, it ends
    private const double ShardLife = 2.0;
    private const double SparkLife = 1.2;
    private const double Gravity = 1800;    // pixels per second squared at 100 %
    private const double SizeBoost = 1.15;  // the artwork was drawn for a 720p screen; a real one looks smaller

    private static readonly Brush[] BulbColors = [Paint.Solid(0xFF4B4B), Paint.Solid(0xFFD24A), Paint.Solid(0x4CD37B), Paint.Solid(0x4AA3FF)];
    private static readonly Brush[] GlowColors = BulbColors.Select(GlowOf).ToArray();
    private static readonly Brush[] ShardColors = [Paint.Solid(0xD0202A), Paint.Solid(0xFF4B4B), Paint.Solid(0xFFD24A), Paint.Solid(0xE8E8F0), Paint.Solid(0x8A0F1A)];
    private static readonly Brush BaubleBrush = MakeBaubleBrush();
    private static readonly Brush Gold = Paint.Solid(0xE0B040);
    private static readonly Brush Highlight = Paint.Solid(0xFFFFFF, 128);
    private static readonly Brush ScratchCore = Paint.Solid(0xFFF7D6);
    private static readonly Brush ScratchGlow = Paint.Solid(0xFFB830, 90);
    private static readonly Brush BurstFill = Paint.Solid(0xFFE36B);
    private static readonly Pen[] SparkPens = [Paint.Line(Paint.Solid(0xFFFFFF), 2), Paint.Line(Paint.Solid(0xFFD24A), 2)];
    private static readonly Brush FlashGlow = MakeFlashGlow();

    private readonly Rect _area;      // what was captured, in this monitor's pixels
    private readonly Size _screen;
    private readonly double _floor;   // where the bauble lands: the top of the taskbar
    private readonly double _s;       // pixels per unit of the artwork
    private readonly double _r;       // the bauble's radius
    private readonly double _stringLength;
    private readonly int _scallops;
    private readonly Point _anchor;   // where the bauble hangs from
    private readonly Point _impact;   // where the bauble is when the paw reaches it
    private readonly Pen _wirePen, _stringPen, _goldPen, _burstPen, _glowPen, _ringPen, _hookPen;
    private Point _breakPoint;        // where the bauble broke
    private readonly Geometry _bands; // the golden waves around the bauble
    private readonly Stopwatch _clock = new();
    private readonly Random _random = new();
    private readonly List<Shard> _shards = [];
    private readonly List<Spark> _sparks = [];
    private Bauble? _bauble;          // exists from the hit on
    private double _t, _brokeAt = double.NaN;
    private bool _finished;

    /// <summary>It is over: the window can close.</summary>
    public event Action? Finished;

    public ChristmasScene(Rect area, Size screen, double floor, double screenScale)
    {
        _area = area;
        _screen = screen;
        _floor = floor;
        _s = screenScale * SizeBoost;
        _r = 34 * _s;
        _stringLength = 70 * _s;
        _scallops = Math.Clamp((int)Math.Round(area.Width / (190 * _s)), 2, 12);
        _anchor = new Point(area.X + (_scallops - 1 - _scallops / 4) * area.Width / _scallops, area.Y); // about three quarters across
        _impact = BaublePosition(ImpactAt);
        _wirePen = Paint.Line(Paint.Solid(0x1C2A1C), 2 * _s);
        _stringPen = Paint.Line(Paint.Solid(0xE8D48A), 1.5 * _s);
        _goldPen = Paint.Line(Gold, 2 * _s);
        _burstPen = Paint.Line(Brushes.White, 3 * _s);
        _glowPen = Paint.Line(ScratchGlow, 9 * _s);
        _ringPen = Paint.Line(Paint.Solid(0xFFF1B0), 4 * _s);
        _hookPen = Paint.Line(Paint.Solid(0x5A4310), 1.5 * _s);
        _bands = MakeBands(_r, _s);
        IsHitTestVisible = false;

        Unloaded += (_, _) => CompositionTarget.Rendering -= OnFrame;
    }

    /// <summary>
    /// Starts the clock. Called once the window has drawn its first frame, so the start of the animation is not spent while the
    /// window is still being put on the screen.
    /// </summary>
    internal void Start()
    {
        _clock.Start();
        CompositionTarget.Rendering += OnFrame;
    }

    /// <summary>Plays the animation up to a second at 60 frames a second without waiting for the clock: for tests.</summary>
    internal void SimulateTo(double seconds)
    {
        const double Frame = 1.0 / 60;
        while (_t < seconds && !_finished)
        {
            _t += Frame;
            Step(_t, Frame);
        }
        InvalidateVisual();
    }

    private static double Sway(double t) => 0.14 * Math.Sin(2.6 * t);

    // The bauble drops from its hook, unrolling the string with a little bounce, instead of just being there.
    private double StringLength(double t) => _stringLength * EaseOutBack(Math.Clamp(t / .3, 0, 1));

    private static double EaseOutBack(double x)
    {
        const double Overshoot = 1.70158;
        return 1 + (Overshoot + 1) * Math.Pow(x - 1, 3) + Overshoot * Math.Pow(x - 1, 2);
    }

    private Point BaublePosition(double t)
    {
        double angle = Sway(t), distance = StringLength(t) + _r;
        return new Point(_anchor.X + distance * Math.Sin(angle), _anchor.Y + distance * Math.Cos(angle));
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        Step(t, Math.Min(0.033, t - _t));
        _t = t;
        InvalidateVisual();
    }

    private void Step(double t, double dt)
    {
        if (t > MaxSeconds)
        {
            Finish();
            return;
        }

        if (t >= ImpactAt && _bauble == null)
        {
            _bauble = new Bauble { X = _impact.X, Y = _impact.Y, Vx = -380 * _s, Vy = -260 * _s };
        }
        if (_bauble is { Alive: true } b)
        {
            b.Vy += Gravity * _s * dt;
            b.X += b.Vx * dt;
            b.Y += b.Vy * dt;
            b.Rotation += b.Vx * dt / _r;
            if (b.Y + _r >= _floor)
            {
                b.Y = _floor - _r;
                if (b.Bounces++ == 0)
                {
                    b.Vy = -b.Vy * .5;
                    b.Vx *= .7;
                }
                else
                {
                    Break(b, t);
                }
            }
        }

        foreach (Shard shard in _shards)
        {
            shard.Age += dt;
            shard.Vy += Gravity * _s * dt;
            shard.X += shard.Vx * dt;
            shard.Y += shard.Vy * dt;
            shard.Rotation += shard.Spin * dt;
            if (shard.Y >= _floor)
            {
                shard.Y = _floor;
                shard.Vy *= -.3;
                shard.Vx *= .6;
                shard.Spin *= .5;
            }
        }
        foreach (Spark spark in _sparks)
        {
            spark.Age += dt;
            spark.Vy += Gravity * .5 * _s * dt;
            spark.X += spark.Vx * dt;
            spark.Y += spark.Vy * dt;
        }
        _shards.RemoveAll(shard => shard.Age > ShardLife);
        _sparks.RemoveAll(spark => spark.Age > SparkLife);

        if (!double.IsNaN(_brokeAt) && t > _brokeAt + ShardLife)
        {
            Finish();
        }
    }

    private void Break(Bauble bauble, double t)
    {
        bauble.Alive = false;
        _brokeAt = t;
        _breakPoint = new Point(bauble.X, bauble.Y);
        for (int i = 0; i < 46; i++)
        {
            double angle = -Math.PI * (.1 + .8 * _random.NextDouble()), speed = (180 + _random.NextDouble() * 520) * _s, size = (7 + _random.NextDouble() * 15) * _s;
            var shape = new StreamGeometry();
            using (StreamGeometryContext ctx = shape.Open())
            {
                ctx.BeginFigure(RandomPoint(size), true, true);
                ctx.LineTo(RandomPoint(size), true, false);
                ctx.LineTo(RandomPoint(size), true, false);
            }
            shape.Freeze();
            _shards.Add(new Shard
            {
                X = bauble.X, Y = bauble.Y, Vx = Math.Cos(angle) * speed, Vy = Math.Sin(angle) * speed,
                Rotation = _random.NextDouble() * 6, Spin = (_random.NextDouble() - .5) * 14, Shape = shape, Fill = ShardColors[i % ShardColors.Length],
            });
        }
        for (int i = 0; i < 40; i++)
        {
            _sparks.Add(new Spark
            {
                X = bauble.X, Y = bauble.Y - 10 * _s, Vx = (_random.NextDouble() - .5) * 760 * _s, Vy = -_random.NextDouble() * 620 * _s,
                Size = (4 + _random.NextDouble() * 6) * _s, Pen = SparkPens[i % 2],
            });
        }
    }

    private Point RandomPoint(double size) => new((_random.NextDouble() - .5) * 2 * size, (_random.NextDouble() - .5) * 2 * size);

    private void Finish()
    {
        if (_finished)
        {
            return;
        }
        _finished = true;
        CompositionTarget.Rendering -= OnFrame;
        Finished?.Invoke();
    }

    /// <summary>What went wrong while drawing, if anything. The animation stops there instead of taking the app down with it.</summary>
    internal Exception? Failure { get; private set; }

    protected override void OnRender(DrawingContext dc)
    {
        try
        {
            Draw(dc);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // A joke is not worth a crash, and an exception while drawing would close the whole app.
            Failure = ex;
            ErrorLog.Default.Write("ChristmasScene", ex);
            Finish();
        }
    }

    private void Draw(DrawingContext dc)
    {
        // The window may be a different scaling than the monitor it was moved to: draw in pixels whatever it is.
        double pixel = 1 / VisualTreeHelper.GetDpi(this).PixelsPerDip;
        dc.PushTransform(new ScaleTransform(pixel, pixel));
        double t = _t;

        DrawLights(dc, t);
        if (t < ImpactAt)
        {
            double angle = Sway(t);
            dc.PushOpacity(Math.Clamp(t / .06, 0, 1));
            DrawString(dc, angle, StringLength(t));
            Point p = BaublePosition(t);
            DrawBauble(dc, p.X, p.Y, angle);
            dc.Pop();
        }
        else
        {
            double k = t - ImpactAt;
            if (FallProgress(t) < 1)
            {
                PushFall(dc, t); // the cut string goes down with the lights it hangs from
                DrawString(dc, Sway(ImpactAt) * Math.Exp(-k * 1.5) * Math.Cos(6 * k), _stringLength); // swinging free meanwhile
                PopFall(dc);
            }
            if (_bauble is { Alive: true } b)
            {
                DrawBauble(dc, b.X, b.Y, b.Rotation);
            }
        }
        foreach (Shard shard in _shards)
        {
            dc.PushTransform(new TranslateTransform(shard.X, shard.Y));
            dc.PushTransform(new RotateTransform(shard.Rotation * 180 / Math.PI));
            dc.PushOpacity(1 - Math.Clamp((shard.Age - ShardLife * .65) / (ShardLife * .35), 0, 1));
            dc.DrawGeometry(shard.Fill, null, shard.Shape);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
        DrawBreakFlash(dc, t);
        foreach (Spark spark in _sparks)
        {
            double size = spark.Size * (.7 + .3 * Math.Sin(spark.Age * 25)); // they twinkle
            dc.PushOpacity(Math.Max(0, 1 - spark.Age / SparkLife));
            dc.DrawLine(spark.Pen, new Point(spark.X - size, spark.Y), new Point(spark.X + size, spark.Y));
            dc.DrawLine(spark.Pen, new Point(spark.X, spark.Y - size), new Point(spark.X, spark.Y + size));
            dc.Pop();
        }

        DrawBurst(dc, t);
        DrawPaw(dc, t);
        DrawScratches(dc, t);
        dc.Pop();
    }

    // The wire hangs in scallops from gold hooks along the top edge. It is strung in a quarter of a second (sagging a little too
    // far and swinging back) and the bulbs light one after another from the left; at the end it fades out.
    private void DrawLights(DrawingContext dc, double t)
    {
        if (Math.Clamp(t / .06, 0, 1) * (1 - FallProgress(t)) <= 0)
        {
            return;
        }

        double segment = _area.Width / _scallops;
        double sag = EaseOutBack(Math.Clamp(t / .25, 0, 1));
        double WireY(double x) => _area.Y + 18 * _s * sag * Math.Sin(Math.PI * ((x - _area.X) % segment / segment));
        var wire = new StreamGeometry();
        using (StreamGeometryContext ctx = wire.Open())
        {
            ctx.BeginFigure(new Point(_area.X, WireY(_area.X)), false, false);
            for (double x = _area.X + 4; x <= _area.Right; x += 4)
            {
                ctx.LineTo(new Point(x, WireY(x)), true, true);
            }
        }

        PushFall(dc, t);
        dc.PushOpacity(Math.Clamp(t / .06, 0, 1));
        dc.DrawGeometry(null, _wirePen, wire);
        for (int hook = 0; hook <= _scallops; hook++)
        {
            double x = _area.X + hook * segment, size = (Math.Abs(x - _anchor.X) < 1 ? 6 : 4.5) * _s; // the bauble's hook is the big one
            dc.DrawEllipse(Gold, _hookPen, new Point(x, _area.Y), size, size);
        }
        int perScallop = Math.Max(2, (int)Math.Round(segment / (38 * _s)));
        for (int i = 1; i < _scallops * perScallop; i++)
        {
            double x = _area.X + i * segment / perScallop;
            if (Math.Abs(x - _anchor.X) < 8 * _s)
            {
                continue; // the bauble hangs here
            }

            double blink = .55 + .45 * Math.Sin(t * 5 + i * 1.7);
            double lit = Math.Clamp((t - .05 - i * .006) / .08, 0, 1); // each one turns on a moment after the one before
            var center = new Point(x, WireY(x) + 7 * _s);
            dc.PushOpacity((.5 + .5 * blink) * lit);
            dc.DrawEllipse(GlowColors[i % 4], null, center, 16 * _s, 16 * _s);
            dc.DrawEllipse(BulbColors[i % 4], null, center, 4 * _s, 6.5 * _s);
            dc.Pop();
        }
        dc.Pop();
        PopFall(dc);
    }

    // The swipe tears the lights off their hooks a moment after the hit: they fall, tilting a little, and fade away. Nothing is
    // left hanging on its own once the bauble is gone.
    private static double FallProgress(double t) => Math.Clamp((t - FallsAt) / FallSeconds, 0, 1);

    private void PushFall(DrawingContext dc, double t)
    {
        double fall = Math.Max(0, t - FallsAt), progress = FallProgress(t);
        dc.PushTransform(new TranslateTransform(0, Gravity * .5 * _s * fall * fall));
        dc.PushTransform(new RotateTransform(10 * progress, _area.X + _area.Width / 2, _area.Y));
        dc.PushOpacity(1 - progress);
    }

    private static void PopFall(DrawingContext dc)
    {
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    private void DrawString(DrawingContext dc, double angle, double length) =>
        dc.DrawLine(_stringPen, _anchor, new Point(_anchor.X + length * Math.Sin(angle), _anchor.Y + length * Math.Cos(angle)));

    private void DrawBauble(DrawingContext dc, double x, double y, double radians)
    {
        dc.PushTransform(new TranslateTransform(x, y));
        dc.PushTransform(new RotateTransform(radians * 180 / Math.PI));
        dc.DrawEllipse(BaubleBrush, null, new Point(0, 0), _r, _r);
        dc.PushClip(new EllipseGeometry(new Point(0, 0), _r, _r));
        dc.DrawGeometry(null, _goldPen, _bands);
        dc.Pop();
        dc.DrawRectangle(Gold, null, new Rect(-7 * _s, -_r - 8 * _s, 14 * _s, 10 * _s));
        dc.DrawEllipse(null, _goldPen, new Point(0, -_r - 11 * _s), 4 * _s, 4 * _s);
        dc.Pop();
        dc.Pop();

        dc.PushTransform(new RotateTransform(28.6, x - _r * .35, y - _r * .38));
        dc.DrawEllipse(Highlight, null, new Point(x - _r * .35, y - _r * .38), _r * .23, _r * .35);
        dc.Pop();
    }

    private double PawX(double t)
    {
        double away = _screen.Width + 300 * _s, hit = _impact.X + _r + 76 * _s, through = 18 * _s;
        if (t < PawEnters)
        {
            return away;
        }
        if (t < ImpactAt)
        {
            return away + (hit - away) * Ease(Math.Clamp((t - PawEnters) / (ImpactAt - PawEnters), 0, 1));
        }
        if (t < ImpactAt + .12)
        {
            return hit - through * ((t - ImpactAt) / .12); // follows through a little after the hit
        }
        double back = Math.Clamp((t - ImpactAt - .12) / .6, 0, 1);
        return hit - through + (away - (hit - through)) * back * back * back;
    }

    private static double Ease(double x) => 1 - Math.Pow(1 - x, 3);

    private void DrawPaw(DrawingContext dc, double t)
    {
        if (t <= PawEnters || t >= ImpactAt + .8)
        {
            return;
        }

        double x = PawX(t), scale = .8 * _s;
        double claws = Math.Clamp((t - (ImpactAt - .3)) / .2, 0, 1) * (1 - Math.Clamp((t - ImpactAt - .2) / .3, 0, 1));
        dc.PushTransform(new TranslateTransform(x, _impact.Y - 6 * _s));
        dc.PushTransform(new RotateTransform(-4.6));
        dc.PushTransform(new ScaleTransform(scale, scale));
        CatPaw.Draw(dc, (_screen.Width - x) / scale + 200, claws);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    // A flash and a ring that spreads from where the bauble breaks.
    private void DrawBreakFlash(DrawingContext dc, double t)
    {
        double u = (t - _brokeAt) / .4; // not broken yet: NaN, which no comparison passes
        if (!(u >= 0 && u <= 1))
        {
            return;
        }

        double radius = (40 + 90 * Ease(u)) * _s, ring = (20 + 110 * Ease(u)) * _s;
        dc.PushOpacity(1 - u);
        dc.DrawEllipse(FlashGlow, null, _breakPoint, radius, radius);
        dc.DrawEllipse(null, _ringPen, _breakPoint, ring, ring);
        dc.Pop();
    }

    // A comic "pow" behind the paw at the moment of the hit.
    private void DrawBurst(DrawingContext dc, double t)
    {
        double u = (t - ImpactAt) / .28;
        if (u < 0 || u > 1)
        {
            return;
        }

        double radius = (30 + 42 * Ease(u)) * _s;
        var star = new StreamGeometry();
        using (StreamGeometryContext ctx = star.Open())
        {
            for (int k = 0; k < 28; k++)
            {
                double r = k % 2 == 1 ? radius * .5 : radius, angle = Math.PI * k / 14;
                var point = new Point(Math.Cos(angle) * r, Math.Sin(angle) * r);
                if (k == 0)
                {
                    ctx.BeginFigure(point, true, true);
                }
                else
                {
                    ctx.LineTo(point, true, false);
                }
            }
        }
        dc.PushTransform(new TranslateTransform(_impact.X, _impact.Y));
        dc.PushTransform(new RotateTransform(17));
        dc.PushOpacity(1 - u * u);
        dc.DrawGeometry(BurstFill, _burstPen, star);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    // Four claw marks that draw themselves from top to bottom, glow and fade away.
    private void DrawScratches(DrawingContext dc, double t)
    {
        double opacity = 1 - Math.Clamp((t - ImpactAt - .5) / 1.3, 0, 1);
        if (t < ImpactAt || opacity <= 0)
        {
            return;
        }

        dc.PushOpacity(opacity);
        for (int i = 0; i < 4; i++)
        {
            double drawn = Math.Clamp((t - ImpactAt - i * .035) / .16, 0, 1);
            if (drawn <= 0)
            {
                continue;
            }

            var start = new Point(_impact.X + (46 + i * 17) * _s, _impact.Y - 95 * _s);
            var control = new Point(_impact.X + (14 + i * 17) * _s, _impact.Y + 4 * _s);
            var end = new Point(_impact.X + (-26 + i * 17) * _s, _impact.Y + 100 * _s);
            const int Steps = 24;
            var left = new Point[Steps + 1];
            var right = new Point[Steps + 1];
            for (int k = 0; k <= Steps; k++)
            {
                double u = (double)k / Steps * drawn, v = 1 - u;
                var at = new Point(v * v * start.X + 2 * v * u * control.X + u * u * end.X, v * v * start.Y + 2 * v * u * control.Y + u * u * end.Y);
                double tx = 2 * v * (control.X - start.X) + 2 * u * (end.X - control.X), ty = 2 * v * (control.Y - start.Y) + 2 * u * (end.Y - control.Y);
                double length = Math.Sqrt(tx * tx + ty * ty), half = (.8 + 5 * Math.Sin(Math.PI * u)) * _s / 2; // thin at both ends
                left[k] = new Point(at.X - ty / length * half, at.Y + tx / length * half);
                right[k] = new Point(at.X + ty / length * half, at.Y - tx / length * half);
            }

            var mark = new StreamGeometry();
            using (StreamGeometryContext ctx = mark.Open())
            {
                ctx.BeginFigure(left[0], true, true);
                ctx.PolyLineTo(left.Skip(1).ToList(), true, false);
                ctx.PolyLineTo(right.AsEnumerable().Reverse().ToList(), true, false);
            }
            dc.DrawGeometry(null, _glowPen, mark);
            dc.DrawGeometry(ScratchCore, null, mark);
        }
        dc.Pop();
    }

    private static Brush GlowOf(Brush bulb)
    {
        Color color = ((SolidColorBrush)bulb).Color;
        var glow = new RadialGradientBrush();
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(150, color.R, color.G, color.B), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1));
        glow.Freeze();
        return glow;
    }

    private static Brush MakeFlashGlow()
    {
        var glow = new RadialGradientBrush();
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 255, 255), 0));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(120, 255, 214, 120), .45));
        glow.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 200, 80), 1));
        glow.Freeze();
        return glow;
    }

    private static Brush MakeBaubleBrush()
    {
        var brush = new RadialGradientBrush { GradientOrigin = new Point(.3, .3) };
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x6B, 0x6B), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xC4, 0x16, 0x1F), .6));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x6E, 0x0A, 0x10), 1));
        brush.Freeze();
        return brush;
    }

    private static Geometry MakeBands(double radius, double s)
    {
        var bands = new StreamGeometry();
        using (StreamGeometryContext ctx = bands.Open())
        {
            foreach (double offset in new[] { -5 * s, 12 * s })
            {
                for (double x = -radius; x <= radius; x += 3 * s)
                {
                    var point = new Point(x, offset + Math.Sin(x / s * .2) * 6 * s);
                    if (x == -radius)
                    {
                        ctx.BeginFigure(point, false, false);
                    }
                    else
                    {
                        ctx.LineTo(point, true, true);
                    }
                }
            }
        }
        bands.Freeze();
        return bands;
    }

    private sealed class Bauble
    {
        public double X, Y, Vx, Vy, Rotation;
        public int Bounces;
        public bool Alive = true;
    }

    private sealed class Shard
    {
        public double X, Y, Vx, Vy, Rotation, Spin, Age;
        public required Geometry Shape;
        public required Brush Fill;
    }

    private sealed class Spark
    {
        public double X, Y, Vx, Vy, Age, Size;
        public required Pen Pen;
    }
}
