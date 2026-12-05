using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Zarpazo.Recording;

/// <summary>What is drawn on top of a recording to make it easier to follow: a halo around the pointer, a ring where the mouse is clicked, and the shortcuts pressed.</summary>
internal sealed class RecordingEffects
{
    private const int VkLeft = 0x01;
    private const int VkRight = 0x02;
    private const int VkMiddle = 0x04;
    private const int HaloRadius = 22;
    private const int HeldRadius = 18;
    private const int RippleMilliseconds = 450;
    private const int RippleStartRadius = 14;
    private const int RippleGrowth = 26;

    // The keys at the bottom, measured with a 25 px letter; everything is scaled together to fit the picture.
    private const float KeyLetter = 25;
    private const float KeyHeight = 56;
    private const float KeyLip = 6;
    private const float KeyMinWidth = 56;
    private const float KeyPadding = 18;
    private const float PlusWidth = 24;
    private const float CountGap = 8;
    private const float ShortcutGap = 30;
    private const float PanelPadding = 16;
    private const float PanelHeight = KeyHeight + KeyLip + 2 * PanelPadding;

    private static readonly (int Key, Color Color)[] Buttons =
    [
        (VkLeft, Color.FromArgb(0xFF, 0xC1, 0x07)),   // amber
        (VkRight, Color.FromArgb(0x42, 0xA5, 0xF5)),  // blue
        (VkMiddle, Color.FromArgb(0x66, 0xBB, 0x6A)), // green
    ];

    private readonly IInputState _input;
    private readonly bool _highlight;
    private readonly float _scale; // the halo and the rings grow with the pointer
    private readonly KeyTracker? _keys;
    private readonly bool[] _held = new bool[Buttons.Length];
    private readonly List<(Point Center, long Start, Color Color)> _ripples = [];
    private Point _cursor;

    public RecordingEffects(IInputState input, bool highlightCursor, bool showKeys, double cursorScale = 1)
    {
        _input = input;
        _highlight = highlightCursor;
        CursorScale = Math.Clamp(cursorScale, 1, 2);
        _scale = (float)CursorScale;
        _keys = showKeys ? new KeyTracker(input) : null;
    }

    /// <summary>How big the pointer is drawn: 1 as on screen.</summary>
    public double CursorScale { get; }

    /// <summary>The effects the options ask for; null when they ask for none, so nothing is done for nothing.</summary>
    public static RecordingEffects? FromOptions(RecordingOptions options) => FromOptions(options, new WindowsInputState());

    /// <param name="input">Where the keyboard and mouse are read, when someone else reads them too.</param>
    public static RecordingEffects? FromOptions(RecordingOptions options, IInputState input) =>
        options.HighlightCursor || options.ShowKeys || options.CursorScale > 1
            ? new RecordingEffects(input, options.HighlightCursor, options.ShowKeys, options.CursorScale)
            : null;

    /// <summary>Reads the mouse and the keyboard. Call it once per picture, before drawing.</summary>
    public void Update(long timeMs)
    {
        _cursor = _input.CursorPosition;
        for (int i = 0; i < Buttons.Length; i++)
        {
            bool down = _input.IsDown(Buttons[i].Key);
            // A click that is over before the next picture is taken still leaves its ring.
            bool clicked = (down && !_held[i]) || (!down && _input.WasPressedSinceLastCheck(Buttons[i].Key));
            if (clicked && _highlight)
            {
                _ripples.Add((_cursor, timeMs, Buttons[i].Color));
            }
            _held[i] = down;
        }
        _ripples.RemoveAll(ripple => timeMs - ripple.Start > RippleMilliseconds);
        _keys?.Update(timeMs);
    }

    /// <summary>The halo and the click rings, drawn before the pointer so the pointer stays on top.</summary>
    /// <param name="origin">Where the picture starts on the screen.</param>
    public void DrawUnderPointer(Graphics graphics, Point origin, long timeMs)
    {
        if (!_highlight)
        {
            return;
        }

        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float x = _cursor.X - origin.X;
        float y = _cursor.Y - origin.Y;

        float haloRadius = HaloRadius * _scale;
        float heldRadius = HeldRadius * _scale;
        using (var halo = new SolidBrush(Color.FromArgb(0x50, 0xFF, 0xEB, 0x3B)))
        {
            graphics.FillEllipse(halo, x - haloRadius, y - haloRadius, haloRadius * 2, haloRadius * 2);
        }

        // While a button is held its ring stays.
        for (int i = 0; i < Buttons.Length; i++)
        {
            if (_held[i])
            {
                using var fill = new SolidBrush(Color.FromArgb(0x60, Buttons[i].Color));
                using var edge = new Pen(Color.FromArgb(0xE0, Buttons[i].Color), 3);
                graphics.FillEllipse(fill, x - heldRadius, y - heldRadius, heldRadius * 2, heldRadius * 2);
                graphics.DrawEllipse(edge, x - heldRadius, y - heldRadius, heldRadius * 2, heldRadius * 2);
            }
        }

        // After the click, a ring that grows and fades.
        foreach ((Point center, long start, Color color) in _ripples)
        {
            double progress = Math.Clamp((timeMs - start) / (double)RippleMilliseconds, 0, 1);
            float radius = (float)(RippleStartRadius + RippleGrowth * progress) * _scale;
            using var pen = new Pen(Color.FromArgb((int)(220 * (1 - progress)), color), 3);
            graphics.DrawEllipse(pen, center.X - origin.X - radius, center.Y - origin.Y - radius, radius * 2, radius * 2);
        }
    }

    /// <summary>The shortcuts pressed lately, drawn as keyboard keys on a dark panel at the bottom of the picture.</summary>
    public void DrawKeys(Graphics graphics, Size size)
    {
        IReadOnlyList<(string Label, int Count)> shortcuts = _keys?.Current ?? [];
        if (shortcuts.Count == 0)
        {
            return;
        }

        GraphicsState state = graphics.Save();
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAlias; // grid fitting does not survive the scaling below
        using var letter = new Font("Segoe UI", KeyLetter, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI", KeyLetter * 0.88f, FontStyle.Bold, GraphicsUnit.Pixel);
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
        float fontSize = Math.Clamp(size.Height / 28f, 14f, 32f);
        float scale = Math.Min(fontSize / KeyLetter, (size.Width - 16) / panelWidth); // a narrow area shrinks them to fit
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
