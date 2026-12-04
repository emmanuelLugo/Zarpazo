using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Zarpazo.Christmas;

namespace Zarpazo.Tests;

public class ChristmasSceneTests
{
    private static ChristmasScene NewScene(double scale = 1) => new(new Rect(300, 150, 700, 360), new Size(1280, 720), 668, scale);

    [Fact]
    public void The_animation_ends_by_itself()
    {
        Sta.Run(() =>
        {
            ChristmasScene scene = NewScene();
            bool finished = false;
            scene.Finished += () => finished = true;

            scene.SimulateTo(2); // the bauble has been hit and is still in the air
            Assert.False(finished);
            scene.SimulateTo(12);
            Assert.True(finished);
        });
    }

    [Fact]
    public void It_ends_even_when_the_area_is_tiny_and_far_from_the_floor()
    {
        Sta.Run(() =>
        {
            var scene = new ChristmasScene(new Rect(0, 0, 40, 30), new Size(1920, 1080), 1030, 2);
            bool finished = false;
            scene.Finished += () => finished = true;
            scene.SimulateTo(12);
            Assert.True(finished);
        });
    }

    [Fact]
    public void The_warm_up_does_not_throw() => Sta.Run(ChristmasEasterEgg.WarmUp);

    // Every single frame, not a few sample moments: the paw once crashed the app in the instant it starts to come in.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Every_frame_can_be_drawn(double scale)
    {
        Sta.Run(() =>
        {
            var scene = new ChristmasScene(new Rect(80, 40, 160, 90), new Size(320, 180), 170, scale / 4);
            var screen = new Grid { Width = 320, Height = 180, Children = { scene } };
            screen.Measure(new Size(320, 180));
            screen.Arrange(new Rect(0, 0, 320, 180));

            int frames = 0;
            bool finished = false;
            scene.Finished += () => finished = true;
            for (int frame = 1; frame <= 60 * 12 && !finished; frame++)
            {
                scene.SimulateTo(frame / 60.0);
                screen.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Render, () => { });
                new RenderTargetBitmap(320, 180, 96, 96, PixelFormats.Pbgra32).Render(screen);
                Assert.Null(scene.Failure);
                frames++;
            }
            Assert.True(finished);
            Assert.True(frames > 200, $"only {frames} frames were drawn");
        });
    }

    // Draws moments of the animation to PNG files when ZARPAZO_SCREENSHOTS names a folder, to look at it without waiting for Christmas.
    [Fact]
    public void Moments_can_be_drawn()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        if (folder == null)
        {
            return;
        }

        Sta.Run(() =>
        {
            ChristmasScene scene = NewScene();
            var screen = new Grid
            {
                Width = 1280,
                Height = 720,
                Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x3C, 0x7A), Color.FromRgb(0x1F, 0x8F, 0xA0), 45),
                Children = { scene },
            };
            screen.Measure(new Size(1280, 720));
            screen.Arrange(new Rect(0, 0, 1280, 720));

            Directory.CreateDirectory(folder);
            foreach (double second in new[] { 0.15, 0.8, 1.05, 1.3, 1.45, 1.6, 1.8, 2.4, 3.4 })
            {
                scene.SimulateTo(second);
                screen.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Render, () => { });
                var target = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
                target.Render(screen);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(target));
                using FileStream file = File.Create(Path.Combine(folder, $"christmas-{second:0.0}.png"));
                encoder.Save(file);
            }
        });
    }
}
