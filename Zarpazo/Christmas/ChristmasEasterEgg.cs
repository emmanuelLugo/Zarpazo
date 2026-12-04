using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rectangle = System.Drawing.Rectangle;

namespace Zarpazo.Christmas;

/// <summary>
/// From the 21st to the 26th of December, copying or saving a capture brings a cat that swats a bauble off the string lights hanging
/// along the top of the captured area. Starting Zarpazo with <see cref="ForceArgument"/> makes it happen any day, to try it.
/// </summary>
internal static class ChristmasEasterEgg
{
    public const string ForceArgument = "--navidad";

    public static bool IsActive(DateTime today, bool forced) => forced || today is { Month: 12, Day: >= 21 and <= 26 };

    /// <summary>
    /// Draws a tiny scene nobody sees, so that the first real animation does not lose its first moments to the code being
    /// compiled for the first time. Only worth doing on the days it can play.
    /// </summary>
    public static void WarmUp()
    {
        try
        {
            var scene = new ChristmasScene(new Rect(20, 10, 160, 80), new Size(320, 180), 170, 1);
            var host = new Grid { Width = 320, Height = 180, Children = { scene } };
            host.Measure(new Size(320, 180));
            host.Arrange(new Rect(0, 0, 320, 180));
            foreach (double second in new[] { 0.2, 1.2, 2.5, 3.2 }) // the strung lights, the hit, and the pieces
            {
                scene.SimulateTo(second);
                host.UpdateLayout();
                new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32).Render(host);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            // Only an optimisation: the animation itself works without it.
        }
    }

    /// <param name="area">What was captured, in physical screen pixels.</param>
    public static void Play(Rectangle area)
    {
        try
        {
            new ChristmasWindow(area).Show();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // A joke is not worth a crash: the capture is already done.
        }
    }
}
