using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brush = System.Drawing.Brush;
using Brushes = System.Drawing.Brushes;
using Color = System.Drawing.Color;
using FontStyle = System.Drawing.FontStyle;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Zarpazo.Recording;

/// <summary>Draws the shortcuts pressed as keyboard keys on a dark panel at the bottom of a picture, the same on a GIF, a saved video and the editor.</summary>
internal static class KeyPainter
{
    // Measured with a 25 px letter; everything is scaled together to fit the picture.
    private const float Letter = 25;
    private const float KeyHeight = 56;
    private const float KeyLip = 6;
    private const float KeyMinWidth = 56;
    private const float KeyPadding = 18;
    private const float PlusWidth = 24;
    private const float CountGap = 8;
    private const float ShortcutGap = 30;
    private const float PanelPadding = 16;
    private const float PanelHeight = KeyHeight + KeyLip + 2 * PanelPadding;

    /// <param name="size">The size of the whole picture, which says how big the keys are and where they go.</param>
    /// <param name="shortcuts">Oldest first, with the times in a row each was pressed.</param>
    public static void Draw(Graphics graphics, Size size, IReadOnlyList<(string Label, int Count)> shortcuts)
    {
        if (shortcuts.Count == 0)
        {
            return;
        }

        GraphicsState state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias; // grid fitting does not survive the scaling below
        using var letter = new Font("Segoe UI", Letter, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", Letter * 0.88f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var centered = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        float TextWidth(string text, Font font) => graphics.MeasureString(text, font, PointF.Empty, centered).Width;

        // From left to right: each key is a cap; "+" and the times it was repeated are plain text.
        var items = new List<(string Text, float X, float Width, bool IsKey)>();
        float right = PanelPadding;
        void Add(string text, float width, bool isKey)
        {
            items.Add((text, right, width, isKey));
            right += width;
        }

        foreach ((string label, int count) in shortcuts)
        {
            if (items.Count > 0)
            {
                right += ShortcutGap;
            }
            string[] keys = KeyLabels.Split(label);
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0)
                {
                    Add("+", PlusWidth, false);
                }
                string name = keys[i] == "Enter" ? "Enter ↵" : keys[i];
                Add(name, Math.Max(KeyMinWidth, TextWidth(name, letter) + 2 * KeyPadding), true);
            }
            if (count > 1)
            {
                right += CountGap;
                string times = $"×{count}";
                Add(times, TextWidth(times, small) + CountGap, false);
            }
        }

        float panelWidth = right + PanelPadding;
        float fontSize = FontSize(size);
        float scale = Math.Min(fontSize / Letter, (size.Width - 16) / panelWidth); // a narrow picture shrinks them to fit
        graphics.TranslateTransform((size.Width - panelWidth * scale) / 2, size.Height - PanelHeight * scale - fontSize);
        graphics.ScaleTransform(scale, scale);

        using var panel = new SolidBrush(Color.FromArgb(0xCD, 0x18, 0x19, 0x1C));
        using var side = new SolidBrush(Color.FromArgb(0xA0, 0xA6, 0xB0));
        using var face = new SolidBrush(Color.FromArgb(0xFA, 0xFB, 0xFC));
        using var ink = new SolidBrush(Color.FromArgb(0x20, 0x21, 0x24));

        void Fill(Brush brush, float x, float y, float width, float height, float radius)
        {
            using GraphicsPath path = RoundedRectangle(new RectangleF(x, y, width, height), radius);
            graphics.FillPath(brush, path);
        }

        Fill(panel, 0, 0, panelWidth, PanelHeight, 18);
        foreach ((string text, float x, float width, bool isKey) in items)
        {
            if (isKey)
            {
                Fill(side, x, PanelPadding, width, KeyHeight + KeyLip, 11);
                Fill(face, x, PanelPadding, width, KeyHeight, 11);
            }
            graphics.DrawString(text, isKey ? letter : small, isKey ? ink : Brushes.White, new PointF(x + width / 2, PanelPadding + KeyHeight / 2), centered);
        }
        graphics.Restore(state);
    }

    /// <summary>How tall the bottom strip of a picture of <paramref name="size"/> that holds the keys is.</summary>
    public static int StripHeight(Size size) => Math.Min(size.Height, (int)Math.Ceiling(FontSize(size) * (PanelHeight / Letter + 1)));

    /// <summary>The bottom strip of a picture of <paramref name="size"/> with only the keys on it, over nothing: for the editor to show.</summary>
    public static BitmapSource Strip(Size size, IReadOnlyList<(string Label, int Count)> shortcuts)
    {
        int height = StripHeight(size);
        var pixels = new byte[size.Width * height * 4];
        GCHandle pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var bitmap = new Bitmap(size.Width, height, size.Width * 4, PixelFormat.Format32bppPArgb, pin.AddrOfPinnedObject());
            using Graphics graphics = Graphics.FromImage(bitmap);
            graphics.TranslateTransform(0, height - size.Height);
            Draw(graphics, size, shortcuts);
        }
        finally
        {
            pin.Free();
        }
        BitmapSource strip = BitmapSource.Create(size.Width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, size.Width * 4);
        strip.Freeze();
        return strip;
    }

    private static float FontSize(Size size) => Math.Clamp(size.Height / 28f, 14f, 32f);

    private static GraphicsPath RoundedRectangle(RectangleF area, float radius)
    {
        float d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(area.X, area.Y, d, d, 180, 90);
        path.AddArc(area.Right - d, area.Y, d, d, 270, 90);
        path.AddArc(area.Right - d, area.Bottom - d, d, d, 0, 90);
        path.AddArc(area.X, area.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
