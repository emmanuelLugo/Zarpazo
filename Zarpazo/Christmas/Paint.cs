using System.Windows.Media;

namespace Zarpazo.Christmas;

/// <summary>Frozen brushes and pens for the Christmas scene: made once and shared, so a frame of the animation creates none.</summary>
internal static class Paint
{
    public static SolidColorBrush Solid(uint rgb, byte alpha = 255)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }

    public static Pen Line(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
