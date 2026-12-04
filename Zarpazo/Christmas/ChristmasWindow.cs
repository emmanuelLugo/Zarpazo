using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Zarpazo.Recording;
using Rectangle = System.Drawing.Rectangle;

namespace Zarpazo.Christmas;

/// <summary>
/// A transparent window over the monitor where a capture was taken, where <see cref="ChristmasScene"/> plays. Clicks go through it,
/// it never takes the focus and it stays out of the next capture; it closes itself when the animation is over.
/// </summary>
internal sealed class ChristmasWindow : Window
{
    /// <param name="area">What was captured, in physical screen pixels.</param>
    public ChristmasWindow(Rectangle area)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;

        System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromRectangle(area);
        Rectangle bounds = screen.Bounds;
        Rectangle shown = Rectangle.Intersect(area, bounds); // an area across two monitors: the animation plays on the bigger part
        var scene = new ChristmasScene(
            new Rect(shown.X - bounds.X, shown.Y - bounds.Y, shown.Width, shown.Height),
            new Size(bounds.Width, bounds.Height),
            screen.WorkingArea.Bottom - bounds.Y,
            WindowNative.ScreenScale(bounds));
        scene.Finished += Close;
        ContentRendered += (_, _) => scene.Start(); // the clock starts when it can be seen, not while the window is still opening
        Content = scene;

        IntPtr hwnd = new WindowInteropHelper(this).EnsureHandle();
        WindowNative.MakeClickThrough(hwnd);
        WindowNative.KeepPixelSize(hwnd);
        WindowNative.ExcludeFromScreenCapture(hwnd);
        WindowNative.Place(hwnd, bounds);
    }
}
