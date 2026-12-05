using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Zarpazo.Recording;

namespace Zarpazo.Tests;

[Collection("Recording")]
public sealed class VideoEditWindowTests : IClassFixture<SampleVideos>, IDisposable
{
    private readonly SampleVideos _samples;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zarpazo.Tests", Guid.NewGuid().ToString("N"));

    public VideoEditWindowTests(SampleVideos samples)
    {
        _samples = samples;
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // Lets the window do its work (opening the video, drawing) for a while, or until the condition holds.
    private static bool Pump(Func<bool> until, int milliseconds = 15000)
    {
        DateTime end = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < end)
        {
            if (until())
            {
                return true;
            }

            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            Thread.Sleep(15);
        }
        return until();
    }

    // Clicks a button from the window's own message loop, as a person would: its awaits then come back to the window's thread.
    private static void ClickLater(System.Windows.Controls.Button button) =>
        button.Dispatcher.BeginInvoke(() => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)));

    [Fact]
    public void The_window_can_be_created_without_failing_while_its_controls_load()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(Path.Combine(_folder, "not-there.mp4")); // opening the file fails later, asynchronously

            Assert.False(window.SaveButton.IsEnabled); // nothing can be saved before the video has opened
            Assert.False(window.CopyButton.IsEnabled);
            window.Close();
        });
    }

    [Fact]
    public void Once_the_video_opens_it_can_be_edited_and_the_buttons_follow_the_edit()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                EditTimeline timeline = window.Timeline!;
                Assert.InRange(timeline.SourceDuration, 2.5, 3.5);
                Assert.True(window.SaveButton.IsEnabled, "the recording can be saved as it is");
                Assert.False(window.NeedsRendering, "nothing to make again before an edit");

                timeline.Split(1);
                timeline.Split(2);
                Pump(() => false, 100);
                Assert.True(window.NeedsRendering);
                Assert.True(window.UndoButton.IsEnabled);
                Assert.True(window.ResetButton.IsEnabled);
                Assert.Contains("Parte 1 de 3", window.KeptText.Text);
                Assert.False(window.MoveLeftMenuItem.IsEnabled); // the first piece has nowhere earlier to go
                Assert.True(window.MoveRightMenuItem.IsEnabled);
                Shot(window, Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS"), "editor-timeline-cuts.png");

                timeline.Move(2, 0);
                timeline.Delete(1);
                timeline.SetMuted(0, true);
                timeline.TrimEnd(0, 3);
                Pump(() => false, 100);
                Assert.Equal(2, timeline.Segments.Count);

                timeline.Reset();
                Pump(() => false, 100);
                Assert.False(window.NeedsRendering, "back to the whole video, nothing to make again");
                Assert.Equal("", window.KeptText.Text); // one whole piece: nothing to say
            }
            finally
            {
                window.Close();
            }
        });
    }

    // Only a recording wider than 1080 px gets a 9:16 canvas narrower than itself (the canvas stops at 1920 high).
    [Fact]
    public async Task A_canvas_narrower_than_the_recording_still_shows_all_of_it()
    {
        string video = Path.Combine(_folder, "hd.mp4");
        var writer = new Mp4Writer(video, 1280, 720, fps: 30, withAudio: false);
        writer.Start();
        var pixels = new byte[1280 * 720 * 4];
        for (int frame = 0; frame < 30; frame++)
        {
            writer.AddVideo(pixels, TimeSpan.FromSeconds(frame / 30.0));
            await Task.Delay(33);
        }
        await writer.FinishAsync();

        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");

                window.AspectTallTile.IsChecked = true;
                window.AspectTallTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 300);

                Assert.True(window.Stage.Width < window.ContentHost.Width, "the case being tested");
                Assert.Null(System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(window.ContentHost));
            }
            finally
            {
                window.Timeline?.Undo(); // with the shape changed, closing would stop to ask whether to discard it
                window.Close();
            }
        });
    }

    [Fact]
    public void The_timeline_fills_the_width_when_the_window_changes_size_at_once()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent) { Width = 1100 };
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                Pump(() => false, 200);

                foreach (double width in new[] { 1600.0, 1200.0 }) // one jump each way, as maximizing and restoring do
                {
                    window.Width = width;
                    Pump(() => false, 300);

                    double drawn = TimelineLayout.Width(window.Timeline!, window.View.PixelsPerSecond);
                    Assert.InRange(drawn, window.Scroller.ViewportWidth - 2, window.Scroller.ViewportWidth);
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_speed_button_shows_the_speed_of_the_chosen_piece()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                EditTimeline timeline = window.Timeline!;
                Pump(() => window.SpeedButton.IsEnabled, 2000);
                Assert.Equal("1×", window.SpeedText.Text);

                timeline.SetSpeed(0, 2);
                Pump(() => false, 100);

                Assert.Equal("2×", window.SpeedText.Text);
                Assert.True(window.NeedsRendering, "a faster piece is made again when saved");
                Assert.InRange(timeline.Duration, 1.25, 1.75);

                // The right-click menu's Velocidad is a list of its own, with the piece's speed ticked...
                var speeds = window.SpeedMenuItem.Items.OfType<System.Windows.Controls.MenuItem>().Where(item => item.IsCheckable).ToList();
                Assert.Equal(VideoSegment.Speeds.Length, speeds.Count);
                Assert.Equal("2×", Assert.Single(speeds, item => item.IsChecked).Header);

                // ...and the dark menu style can show such a list (it once drew only the title, so it never opened).
                var header = new System.Windows.Controls.MenuItem { Header = "Velocidad" };
                header.Items.Add(new System.Windows.Controls.MenuItem { Header = "2×" });
                window.SpeedButton.ContextMenu.Items.Add(header);
                header.Style = (Style)window.FindResource(typeof(System.Windows.Controls.MenuItem));
                Assert.True(header.ApplyTemplate());
                Assert.NotNull(header.Template.FindName("PART_Popup", header));
                window.SpeedButton.ContextMenu.Items.Remove(header);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo(); // with the speed changed, closing would stop to ask whether to discard it
                }
                window.Close();
            }
        });
    }

    [Fact]
    public void An_edited_video_is_saved_where_asked_without_touching_the_recording()
    {
        string copy = Path.Combine(_folder, "recording.mp4");
        string chosen = Path.Combine(_folder, "elegido.mp4");
        File.Copy(_samples.Silent, copy);

        Sta.Run(() =>
        {
            var window = new VideoEditWindow(copy) { AskSavePath = () => chosen };
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                window.Timeline!.Split(1);
                window.Timeline.Delete(0);
                ClickLater(window.SaveButton);

                Assert.True(Pump(() => File.Exists(chosen) && window.SaveButton.IsEnabled, 40000), "the video should be saved");
                Assert.True(File.Exists(copy), "the recording is left as it was");
                Assert.Equal(Path.Combine(_folder, "recording_editado.mp4"), window.Delivery.ReadyPath);
                Assert.Equal(Visibility.Visible, window.ShowInFolderButton.Visibility);
                Assert.Contains("Guardado", window.DeliveryText.Text);
            }
            finally
            {
                window.Close(); // saved, so closing asks nothing
            }
        });
    }

    [Fact]
    public void Cancelling_a_save_leaves_nothing_behind_and_the_editor_ready()
    {
        string copy = Path.Combine(_folder, "recording.mp4");
        string chosen = Path.Combine(_folder, "elegido.mp4");
        File.Copy(_samples.Silent, copy);

        Sta.Run(() =>
        {
            var window = new VideoEditWindow(copy) { AskSavePath = () => chosen };
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                window.Timeline!.Split(1);
                window.Timeline.Delete(0);
                ClickLater(window.SaveButton);
                ClickLater(window.CancelWorkButton); // right after the save starts

                Assert.True(Pump(() => window.DeliveryText.Text.StartsWith("Cancelado") && window.SaveButton.IsEnabled, 40000), "the save should stop");
                Assert.Equal(Visibility.Collapsed, window.CancelWorkButton.Visibility);
                Assert.False(window.Delivery.Delivered);
                Assert.Equal([copy], Directory.GetFiles(_folder));
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo(); // with changes left, closing would stop to ask whether to discard them
                }
                window.Close();
            }
        });
    }

    [Fact]
    public void Silences_are_marked_before_they_are_cut()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound, delivery: new VideoDelivery(_samples.WithSound, Path.Combine(_folder, "listo.mp4")));
            window.Show();
            try
            {
                Assert.True(Pump(() => window.PausesButton.IsEnabled), "the sound should be read");
                ClickLater(window.PausesButton);
                Assert.True(Pump(() => window.PausesPanel.Visibility == Visibility.Visible));
                Assert.Equal("No hay silencios que quitar con estas opciones.", window.PausesSummary.Text); // a steady tone
                Assert.False(window.PausesApplyButton.IsEnabled);

                // 1 s of voice, 1.2 s of nothing, 0.8 s of voice. The panel follows the choice made.
                window.ShowSound(new SoundLevels([.. Enumerable.Range(0, 150).Select(block => block is >= 50 and < 110 ? 0f : 0.2f)]));
                window.PausesLongTile.IsChecked = true;
                window.PausesLongTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(Pump(() => window.View.MarkedStretches is { Count: 0 }), "1.2 s is not a long pause");

                window.PausesUsualTile.IsChecked = true;
                window.PausesUsualTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(Pump(() => window.View.MarkedStretches is { Count: 1 }));
                Assert.StartsWith("1 pausa en rojo", window.PausesSummary.Text);
                Assert.Single(window.Timeline!.Segments); // marked, not yet cut
                Shot(window, Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS"), "editor-silences.png");

                ClickLater(window.PausesApplyButton);
                Assert.True(Pump(() => window.Timeline.Segments.Count == 2));
                Assert.Equal(Visibility.Collapsed, window.PausesPanel.Visibility);
                Assert.Null(window.View.MarkedStretches);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo();
                }
                window.Close();
            }
        });
    }

    [Fact]
    public void The_shortcuts_recorded_with_a_video_are_drawn_on_it_and_can_be_taken_out()
    {
        string copy = Path.Combine(_folder, "keys.mp4");
        File.Copy(_samples.Silent, copy);
        new CursorTrack(320, 180, [], [], Keys: [new KeyPress(0, "Ctrl+C")]).Save(copy); // pointer already in the pictures

        Sta.Run(() =>
        {
            var window = new VideoEditWindow(copy);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                Assert.True(Pump(() => window.KeysImage.Visibility == Visibility.Visible), "the keys show on the preview");
                Assert.True(window.NeedsRendering, "the keys alone make a different video");
                Assert.Equal(Visibility.Visible, window.KeysBox.Visibility);
                Assert.True(window.KeysBox.IsChecked);

                window.Timeline!.SetKeysHidden(true);
                Pump(() => false, 100);
                Assert.False(window.KeysBox.IsChecked);
                Assert.Equal(Visibility.Collapsed, window.KeysImage.Visibility);
                Assert.False(window.NeedsRendering);
                Assert.True(VideoProject.FromJson(window.CurrentProject!.ToJson())!.KeysHidden);

                window.Timeline.Undo();
                Pump(() => false, 100);
                Assert.True(window.KeysBox.IsChecked);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void A_fade_chosen_in_the_export_panel_belongs_to_the_edit()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent, delivery: new VideoDelivery(_samples.Silent, Path.Combine(_folder, "listo.mp4")));
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                window.FadeOutBox.IsChecked = true;
                window.FadeOutBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

                Assert.Equal(new VideoFades(Out: true), window.Timeline!.Fades);
                Assert.True(window.NeedsRendering);

                window.Timeline.Undo();
                Assert.False(window.FadeOutBox.IsChecked);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo();
                }
                window.Close();
            }
        });
    }

    [Fact]
    public void Copying_a_recording_with_nothing_to_change_hands_it_out_as_it_is()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent, delivery: new VideoDelivery(_samples.Silent, Path.Combine(_folder, "listo.mp4")));
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                ClickLater(window.CopyButton);

                Assert.True(Pump(() => window.Delivery.Delivered, 10000), "the video should be ready");
                Assert.Equal(new FileInfo(_samples.Silent).Length, new FileInfo(Path.Combine(_folder, "listo.mp4")).Length);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void A_recording_with_clicks_opens_with_its_zooms_ready_to_save_without_asking_to_discard_them()
    {
        string copy = Path.Combine(_folder, "clicked.mp4");
        File.Copy(_samples.Silent, copy);
        new CursorTrack(320, 180, [new CursorSample(0, 80, 45)], [new CursorClick(1500, 1600, 80, 45, ClickButton.Left)]).Save(copy);

        Sta.Run(() =>
        {
            var window = new VideoEditWindow(copy);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                ZoomRegion zoom = Assert.Single(window.Timeline!.Zooms);
                Assert.Equal((0.25, 0.25), (zoom.FocusX, zoom.FocusY));
                Pump(() => false, 100);
                Assert.True(window.NeedsRendering, "the zooms alone make a different video");
                Assert.False(window.UndoButton.IsEnabled, "the automatic zooms are where the edit starts");
                Assert.True(window.AutoZoomButton.IsEnabled);

                window.Lane.SelectedZoom = 0;
                Pump(() => false, 100);
                Assert.Equal(Visibility.Visible, window.ZoomDetails.Visibility);
                Assert.Equal(Visibility.Visible, window.FocusLayer.Visibility); // the whole picture, to choose where it looks
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void An_older_recording_without_clicks_opens_without_zooms_and_can_still_get_one_by_hand()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                Assert.Empty(window.Timeline!.Zooms);
                Assert.False(window.AutoZoomButton.IsEnabled);

                window.AddZoomButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 100);
                Assert.Single(window.Timeline.Zooms);
                Assert.True(window.UndoButton.IsEnabled);
                Assert.True(window.Timeline.HasChanges);

                window.Timeline.Undo(); // or closing would ask whether to throw the zoom away
                Assert.False(window.Timeline.HasChanges);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void Turning_the_frame_on_puts_the_recording_on_a_background_and_makes_it_worth_saving()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                Assert.False(window.NeedsRendering,
                    $"edited {window.Timeline!.IsEdited}, zooms {window.Timeline.Zooms.Count}, frame {window.FrameBox.IsChecked}, track {window.Track != null}, look {window.Look}, timeline {window.Timeline.Look}, undo {window.Timeline.CanUndo}");
                Assert.Equal(Zarpazo.Output.BeautifyBackground.All.Count, window.FrameBackgrounds.Children.Count);

                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 300);

                Assert.Equal(Visibility.Visible, window.Backdrop.Visibility);
                Assert.True(window.ContentHost.RenderTransform.Value.M11 < 1, "the recording is smaller, inside its frame");
                Assert.True(window.NeedsRendering, "a framed video is a different video");
                Assert.False(window.Timeline!.HasChanges, "the frame is a style, not an edit to discard");
                Shot(window, folder, "editor-frame.png");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_frame_takes_a_look_and_a_background_of_ones_own_and_undo_brings_the_old_one_back()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound)
            {
                AskColor = _ => System.Windows.Media.Color.FromRgb(255, 0, 0),
            };
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);

                Assert.Equal(VideoFrameStyle.Looks.Count, window.FrameLooks.Children.Count);
                var dark = (System.Windows.Controls.Button)window.FrameLooks.Children.OfType<System.Windows.Controls.Button>().Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Oscuro");
                dark.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal("grafito", window.Look.Frame.Background);
                Assert.Equal("Oscuro", window.FrameLookName.Text);
                Assert.True(window.Look.Frame.Enabled, "a look changes the shape and the background, not the switch");

                window.FrameFromButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.StartsWith("custom:#FF0000:", window.Look.Frame.Background);
                Assert.DoesNotContain(window.FrameBackgrounds.Children.OfType<System.Windows.Controls.RadioButton>(), swatch => swatch.IsChecked == true);
                Assert.True(window.FrameAngleRow.IsEnabled, "two colours have a slant");
                Shot(window, folder, "editor-frame-custom.png");

                window.Timeline!.Undo();
                Pump(() => false, 200);
                Assert.Equal("grafito", window.Look.Frame.Background);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_frame_puts_a_title_bar_and_a_line_round_the_recording_and_undo_takes_them_away()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound)
            {
                AskColor = _ => System.Windows.Media.Color.FromRgb(0, 200, 255),
            };
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(Visibility.Collapsed, window.BarHost.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FrameRing.Visibility);
                Assert.False(window.FrameBarToneRow.IsEnabled, "the tone is of the bar: nothing to choose without one");
                double plainScale = window.ContentHost.RenderTransform.Value.M11;

                window.FrameBarMac.IsChecked = true; // a click on the Mac tile
                Pump(() => false, 200);
                Assert.Equal(WindowBar.Mac, window.Look.Frame.Bar);
                Assert.Equal(Visibility.Visible, window.BarHost.Visibility);
                Assert.True(window.FrameBarToneRow.IsEnabled);
                Assert.True(window.ContentHost.RenderTransform.Value.M11 < plainScale, "the recording makes room for the bar");
                Assert.True(window.BarHost.Margin.Top < window.ContentHost.RenderTransform.Value.OffsetY, "the bar is above the recording");

                window.FrameBarLight.IsChecked = true;
                window.FrameBorderSlider.Value = 0.004;
                Pump(() => false, 200);
                Assert.True(window.Look.Frame.LightBar);
                Assert.Equal(Visibility.Visible, window.FrameRing.Visibility);

                window.FrameBorderColorButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal("#00C8FF", window.Look.Frame.BorderColor);
                window.FrameBarToneRow.BringIntoView(); // the bar's choices are at the end of a long panel
                Pump(() => false, 200);
                Shot(window, folder, "editor-frame-bar.png");

                window.FrameBarNone.IsChecked = true;
                Pump(() => false, 200);
                Assert.Equal(Visibility.Collapsed, window.BarHost.Visibility);
                Assert.Equal(plainScale, window.ContentHost.RenderTransform.Value.M11, 6);

                window.Timeline!.Undo();
                Pump(() => false, 200);
                Assert.Equal(WindowBar.Mac, window.Look.Frame.Bar);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_frame_gives_each_side_its_own_room_and_tunes_the_shadow()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound)
            {
                AskColor = _ => System.Windows.Media.Color.FromRgb(255, 80, 0),
            };
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(Visibility.Visible, window.FramePaddingRow.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FrameSidesPanel.Visibility);
                double middle = window.ContentHost.RenderTransform.Value.OffsetY;

                window.FrameSidesBox.IsChecked = true;
                window.FrameSidesBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.True(window.Look.Frame.PaddingBySide);
                Assert.Equal(window.Look.Frame.Padding, window.Look.Frame.PaddingBottom);
                Assert.Equal(Visibility.Visible, window.FrameSidesPanel.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FramePaddingRow.Visibility);
                Assert.Equal(middle, window.ContentHost.RenderTransform.Value.OffsetY, 3); // nothing jumps when switching

                window.FrameBottomSlider.Value = 0.25;
                Pump(() => false, 200);
                Assert.Equal(0.25, window.Look.Frame.PaddingBottom, 3);
                Matrix placed = window.ContentHost.RenderTransform.Value;
                double bottomEdge = placed.OffsetY + window.ContentHost.Height * placed.M22;
                Assert.True(bottomEdge <= window.Scene.Height * (1 - 0.25) + 1, "the room asked for below is left free");
                Assert.True(placed.M11 < 0.9, "the recording is smaller to leave it");

                window.FrameShadowBlurSlider.Value = 0.06;
                window.FrameShadowColorButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(0.06, window.Look.Frame.ShadowBlur, 3);
                Assert.Equal("#FF5000", window.Look.Frame.ShadowColor);
                Assert.Equal(System.Windows.Media.Color.FromRgb(255, 80, 0), ((System.Windows.Media.Effects.DropShadowEffect)window.ShadowCard.Effect).Color);
                window.FrameShadowColorButton.BringIntoView();
                Pump(() => false, 200);
                Shot(window, folder, "editor-frame-sides.png");

                window.Timeline!.Undo();
                Pump(() => false, 200);
                Assert.Equal("#000000", window.Look.Frame.ShadowColor);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_frame_panel_keeps_the_rest_of_the_options_behind_a_button_and_offers_the_way_back_only_after_a_change()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound)
            {
                AskColor = _ => System.Windows.Media.Color.FromRgb(10, 200, 90),
            };
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);

                Assert.Equal(Visibility.Hidden, window.FrameResetButton.Visibility);
                Assert.Equal("Demo", window.FrameLookName.Text);
                System.Windows.Controls.RadioButton[] swatches = window.FrameBackgrounds.Children.OfType<System.Windows.Controls.RadioButton>().ToArray();
                Assert.Equal(7, swatches.Count(s => s.Visibility == Visibility.Visible));

                // A background from further down the list still shows in the row once chosen.
                swatches.Single(s => (string)s.Tag == "coral").IsChecked = true;
                Pump(() => false, 200);
                Assert.Equal(7, swatches.Count(s => s.Visibility == Visibility.Visible));
                Assert.Equal(Visibility.Visible, swatches.Single(s => (string)s.Tag == "coral").Visibility);
                Assert.Equal("Coral", window.FrameBackgroundName.Text);
                Assert.Equal("Personalizado", window.FrameLookName.Text);
                Assert.Equal(Visibility.Visible, window.FrameResetButton.Visibility);

                // Closed, then open: every background, and the options of the shadow.
                Assert.Equal(Visibility.Collapsed, window.FrameBackgroundExtras.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FrameShadowDetails.Visibility);
                Shot(window, folder, "editor-frame-closed.png");
                foreach (System.Windows.Controls.Primitives.ToggleButton more in new[] { window.FrameBackgroundMore, window.FrameShadowMore, window.FrameBorderMore })
                {
                    more.IsChecked = true;
                    more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                }
                window.FrameBarMac.IsChecked = true;
                Pump(() => false, 200);
                Assert.All(swatches, s => Assert.Equal(Visibility.Visible, s.Visibility));
                Assert.Equal(Visibility.Visible, window.FrameBackgroundExtras.Visibility);
                Assert.Equal(Visibility.Visible, window.FrameShadowDetails.Visibility);
                Shot(window, folder, "editor-frame-open.png");

                window.FrameResetButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(WindowBar.None, window.Look.Frame.Bar);
                Assert.Equal("violeta", window.Look.Frame.Background);
                Assert.Equal(Visibility.Hidden, window.FrameResetButton.Visibility);

                // The panel remembers what was open: close it again, so other tests start from a closed one.
                foreach (System.Windows.Controls.Primitives.ToggleButton more in new[] { window.FrameBackgroundMore, window.FrameShadowMore, window.FrameBorderMore })
                {
                    more.IsChecked = false;
                    more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    // A copy of the sample with a pointer track: recorded without the pointer (as videos are now), or with it painted in.
    private string WithTrack(bool pointerInPicture)
    {
        string video = Path.Combine(_folder, pointerInPicture ? "old.mp4" : "clean.mp4");
        File.Copy(_samples.Silent, video);
        var moves = Enumerable.Range(0, 90).Select(i => new CursorSample(i * 33, 40 + i * 2, 60 + i)).ToList();
        new CursorTrack(320, 180, moves, [], pointerInPicture).Save(video);
        return video;
    }

    [NeedsGpuFact]
    public void A_video_recorded_without_the_pointer_shows_the_one_that_will_be_drawn_and_a_new_style_is_worth_saving()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        string video = WithTrack(pointerInPicture: false);
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                Assert.True(window.CursorBox.IsEnabled);
                Assert.True(window.ZoomFollowBox.IsEnabled && window.ZoomFollowBox.IsChecked == true);
                Assert.Equal(Visibility.Visible, window.PointerLayer.Visibility);
                Assert.Equal(Visibility.Visible, window.PointerGlyph.Visibility);
                Assert.Equal(Enum.GetValues<CursorShape>().Length, window.CursorShapes.Children.Count);
                Assert.Equal(1 + Enum.GetValues<ClickTint>().Length, window.CursorFills.Children.Count); // its own colour first
                Assert.Equal(Visibility.Hidden, window.CursorResetButton.Visibility);
                Assert.Equal(Visibility.Collapsed, window.CursorMotionDetails.Visibility);
                Assert.Equal(Visibility.Collapsed, window.CursorSizeDetails.Visibility);
                Assert.True(window.NeedsRendering, "the pointer has to be drawn in");

                window.CursorTab.IsChecked = true;
                Assert.Equal(Visibility.Visible, window.CursorPanel.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FramePanel.Visibility);
                window.CursorSizeSlider.Value = 3;
                Pump(() => false, 200);

                Assert.Equal(3, window.PointerStyle.Size);
                Assert.False(window.Timeline!.HasChanges, "the pointer is a style, not an edit to discard");
                Shot(window, folder, "editor-cursor.png");

                ((System.Windows.Controls.RadioButton)window.CursorShapes.Children[(int)CursorShape.ModernArrow]).IsChecked = true;
                ((System.Windows.Controls.RadioButton)window.CursorFills.Children[1 + (int)ClickTint.Green]).IsChecked = true;
                window.CursorEdgeSlider.Value = 2;
                Pump(() => false, 200);
                Assert.Equal((CursorShape.ModernArrow, ClickTint.Green, 2.0), (window.PointerStyle.Shape, window.PointerStyle.Fill, window.PointerStyle.Edge));
                Assert.Equal("Flecha moderna", window.CursorShapeName.Text);
                Shot(window, folder, "editor-cursor-green.png");

                ((System.Windows.Controls.RadioButton)window.CursorFills.Children[0]).IsChecked = true; // its own colour
                window.CursorEdgeSlider.Value = 1;
                ((System.Windows.Controls.RadioButton)window.CursorShapes.Children[(int)CursorShape.Gamer]).IsChecked = true;
                Pump(() => false, 200);
                Assert.Equal((CursorShape.Gamer, (ClickTint?)null), (window.PointerStyle.Shape, window.PointerStyle.Fill));
                Assert.Null(window.PointerGlyph.Effect); // it glows instead of casting a shadow
                Assert.NotNull(window.PointerGlow.Data);
                Assert.False(window.CursorTints.IsEnabled);
                Shot(window, folder, "editor-cursor-gamer.png");

                window.CursorCinematicTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(window.PointerStyle.Smoothing > CursorStyle.Default.Smoothing);
                ((System.Windows.Controls.RadioButton)window.CursorTints.Children[(int)ClickTint.Red]).IsChecked = true;
                ((System.Windows.Controls.RadioButton)window.CursorShapes.Children[(int)CursorShape.Dot]).IsChecked = true;
                Assert.Equal(ClickTint.Red, window.PointerStyle.Tint);
                Assert.False(window.CursorSwayRow.IsEnabled);
                Pump(() => false, 100);
                Shot(window, folder, "editor-cursor-dot.png");

                window.CursorHaloBox.IsChecked = true;
                window.CursorHaloBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 100);
                Assert.True(window.PointerStyle.Halo);
                window.CursorFocusBox.IsChecked = true;
                window.CursorFocusBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(window.PointerStyle.Focus);
                window.CursorHaloBox.BringIntoView();
                Pump(() => false, 100);
                Shot(window, folder, "editor-cursor-halo.png");

                window.CursorMotionMore.IsChecked = true;
                window.CursorMotionMore.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 100);
                Assert.Equal(Visibility.Visible, window.CursorMotionDetails.Visibility);
                Assert.Equal("Punto", window.CursorShapeName.Text);
                Assert.Equal(Visibility.Visible, window.CursorResetButton.Visibility);
                window.CursorShapeName.BringIntoView();
                Pump(() => false, 100);
                Shot(window, folder, "editor-cursor-motion.png");
                window.CursorMotionMore.IsChecked = false; // the panel remembers what was open
                window.CursorMotionMore.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

                window.CursorBox.IsChecked = false;
                window.CursorBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 100); // drawn again with the next frame
                Assert.Equal(Visibility.Collapsed, window.PointerLayer.Visibility);
                Assert.False(window.CursorOptions.IsEnabled);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void Choosing_a_click_effect_plays_the_nearest_click_and_goes_back()
    {
        string video = WithTrack(pointerInPicture: false);
        new CursorTrack(320, 180, [new CursorSample(0, 40, 60)], [new CursorClick(1500, 1500, 40, 60, ClickButton.Left)], PointerInPicture: false).Save(video);
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                string before = window.PositionText.Text;
                object idle = window.PlayButton.ToolTip;

                ((System.Windows.Controls.RadioButton)window.CursorClicks.Children[(int)ClickEffect.Sparks]).IsChecked = true;

                Assert.NotEqual(idle, window.PlayButton.ToolTip); // playing
                Assert.NotEqual(before, window.PositionText.Text);
                Assert.True(Pump(() => Equals(window.PlayButton.ToolTip, idle), 8000), "the sample should end by itself");
                Assert.Equal(before, window.PositionText.Text);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void A_video_with_the_pointer_painted_in_offers_no_other_and_says_why()
    {
        string video = WithTrack(pointerInPicture: true);
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                Assert.False(window.CursorBox.IsEnabled);
                Assert.Equal(Visibility.Visible, window.CursorNote.Visibility);
                Assert.Equal(Visibility.Collapsed, window.PointerLayer.Visibility);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void The_crop_is_chosen_on_the_whole_picture_shown_as_the_result_elsewhere_and_undone_like_any_edit()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        string video = WithTrack(pointerInPicture: false);
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                EditTimeline timeline = window.Timeline!;

                window.CropTab.IsChecked = true;
                Pump(() => false, 100);
                Assert.Equal(Visibility.Visible, window.CropPanel.Visibility);
                Assert.Equal(Visibility.Visible, window.CropLayer.Visibility);
                Assert.Equal(Visibility.Collapsed, window.PointerLayer.Visibility);
                Assert.Equal(Visibility.Hidden, window.CropResetButton.Visibility);

                // A drag along the "Inferior" row is one step to undo.
                timeline.BeginGesture();
                window.CropBottomSlider.Value = 0.1;
                window.CropBottomSlider.Value = 0.2;
                timeline.EndGesture();
                window.CropLeftSlider.Value = 0.25;
                Pump(() => false, 200);

                Assert.Equal(new VideoCrop(0.25, 0, 0, 0.2), timeline.Crop);
                Assert.Equal(320.0, window.Stage.Width); // chosen on the whole recording
                Assert.Equal("20 %", window.CropBottomText.Text.Replace(" ", " "));
                Assert.True(window.NeedsRendering, "a cropped video is a different video");
                Assert.True(timeline.HasChanges);
                Assert.Equal(Visibility.Visible, window.CropResetButton.Visibility);
                Shot(window, folder, "editor-crop-choosing.png");

                window.FrameTab.IsChecked = true; // elsewhere, the result
                Pump(() => false, 200);
                CropArea area = CropArea.For(timeline.Crop, 320, 180);
                Assert.Equal(Visibility.Collapsed, window.CropLayer.Visibility);
                Assert.Equal((double)area.Width, window.Stage.Width);
                Assert.Equal((double)area.Height, window.Stage.Height);
                Assert.Equal(-area.Pixels.X, System.Windows.Controls.Canvas.GetLeft(window.Player));
                Assert.NotNull(window.ContentHost.Clip);
                Shot(window, folder, "editor-crop-result.png");

                window.UndoButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(new VideoCrop(0, 0, 0, 0.2), timeline.Crop);
                window.UndoButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(VideoCrop.None, timeline.Crop);
                Assert.Equal(0.0, window.CropBottomSlider.Value);
                Assert.Equal(320.0, window.Stage.Width);
                Assert.Null(window.ContentHost.Clip);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo();
                }
                window.Close();
            }
        });
    }

    [Fact]
    public void The_export_panel_sets_size_quality_and_rate_without_being_an_edit_and_is_remembered()
    {
        var store = new Zarpazo.Settings.SettingsStore(Path.Combine(_folder, "settings.json"));
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent, store);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                window.ExportTab.IsChecked = true;
                Assert.Equal(Visibility.Visible, window.ExportPanel.Visibility);
                Assert.Equal(Visibility.Collapsed, window.FramePanel.Visibility);
                Assert.True(window.ResolutionOriginalTile.IsChecked);
                Assert.True(window.FpsAutoTile.IsChecked);
                Assert.False(window.NeedsRendering, "the recording is saved as it is until something changes");
                Assert.False(window.ExportResetButton.IsEnabled);
                Assert.Equal(Visibility.Hidden, window.ExportResetButton.Visibility);

                window.ResolutionLowTile.IsChecked = true;
                window.ResolutionLowTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.QualityLightTile.IsChecked = true;
                window.QualityLightTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.Fps24Tile.IsChecked = true;
                window.Fps24Tile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

                Assert.Equal(new VideoExportOptions(ExportResolution.Low, ExportQuality.Light, 24), window.Export);
                Assert.True(window.NeedsRendering, "a smaller video is drawn again when saved");
                Assert.False(window.Timeline!.HasChanges, "it is no edit: nothing to discard, nothing to undo");
                Assert.False(window.Timeline.CanUndo);
                Assert.True(window.ExportResetButton.IsEnabled);
                Assert.Equal(Visibility.Visible, window.ExportResetButton.Visibility);
                Assert.Contains("px", window.ExportSizeText.Text);
                Pump(() => false, 200);
                Shot(window, Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS"), "editor-export.png");
                Assert.Equal(new VideoExportOptions(ExportResolution.Low, ExportQuality.Light, 24), store.Current.VideoExport); // for the next video

                window.ExportResetButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal(VideoExportOptions.Default, window.Export);
                Assert.True(window.ResolutionOriginalTile.IsChecked);
                Assert.False(window.NeedsRendering);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public void Another_shape_makes_the_stage_a_canvas_with_the_recording_in_the_middle_and_undo_brings_the_old_one_back()
    {
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.Silent);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), "the video should open");
                window.ExportTab.IsChecked = true;
                Pump(() => false, 200);
                double width = window.Stage.Width, height = window.Stage.Height;
                Assert.True(window.AspectOriginalTile.IsChecked);
                Assert.False(window.NeedsRendering);

                window.AspectTallTile.IsChecked = true;
                window.AspectTallTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => Math.Abs(window.Stage.Height - height) > 1, 3000);

                Assert.Equal(VideoAspect.Tall, window.Timeline!.Aspect);
                Assert.Equal(9 / 16.0, window.Stage.Width / window.Stage.Height, 2); // the stage is the video: tall now
                Assert.Equal(width, window.ContentHost.Width); // the recording keeps its own size inside it
                Assert.Equal(Visibility.Visible, window.Backdrop.Visibility); // the background shows with no frame chosen
                Assert.True(window.NeedsRendering, "another shape is drawn again when saved");
                Assert.True(window.Timeline.HasChanges);
                Assert.Contains("×", window.ExportSizeText.Text);
                Shot(window, Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS"), "editor-format.png");

                window.Timeline.Undo();
                Pump(() => Math.Abs(window.Stage.Height - height) < 1, 3000);
                Assert.Equal((width, height), (window.Stage.Width, window.Stage.Height));
                Assert.True(window.AspectOriginalTile.IsChecked); // the panel follows undo
                Assert.False(window.NeedsRendering);
                Assert.Equal(Visibility.Collapsed, window.Backdrop.Visibility);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo();
                }
                window.Close();
            }
        });
    }

    [NeedsGpuFact]
    public void A_preset_brings_back_frame_cursor_and_zoom_style_at_once_and_one_undo_takes_it_away()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        string video = WithTrack(pointerInPicture: false);
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(video);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null), $"the video should open: {window.KeptText.Text}");
                EditTimeline timeline = window.Timeline!;
                timeline.AddZoom(new ZoomRegion(0.5, 2, 1.5, 0.5, 0.5));

                // A tutorial look: framed, a big pointer, close and quick zooms.
                window.FrameBox.IsChecked = true;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.CursorSizeSlider.Value = 3;
                window.ZoomTab.IsChecked = true;
                window.ZoomStyleDepthSlider.Value = 2;
                window.ZoomFocusedTile.IsChecked = true;
                window.ZoomFocusedTile.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.ZoomConnectBox.IsChecked = false; // each zoom goes back out before the next
                window.ZoomConnectBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(new ZoomStyle(2, ZoomMotion.Focused, false), window.Look.Zoom);
                Assert.Equal(2, timeline.Zooms[0].Scale); // the video's zooms follow the depth
                Assert.Equal(Visibility.Visible, window.ZoomStyleResetButton.Visibility);
                Shot(window, folder, "editor-zoom-style.png");

                Assert.True(window.SavePreset("Tutorial"));
                VideoLook tutorial = window.Look;
                Assert.False(window.SavePreset("   "));
                Assert.Single(window.Presets);

                // Back to the plain look, then the preset in one click.
                window.FrameBox.IsChecked = false;
                window.FrameBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                window.CursorSizeSlider.Value = 1.5;
                window.ZoomStyleDepthSlider.Value = 1.5;
                window.ZoomConnectBox.IsChecked = true;
                window.ZoomConnectBox.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                VideoLook plain = window.Look;
                Assert.NotEqual(tutorial, plain);

                Assert.True(window.ApplyPreset("tutorial"));
                Pump(() => false, 200);
                Assert.Equal(tutorial, window.Look);
                Assert.Equal(Visibility.Visible, window.Backdrop.Visibility);
                Assert.Equal(3, window.CursorSizeSlider.Value); // the panels show it
                Assert.True(window.ZoomFocusedTile.IsChecked);
                Assert.False(window.ZoomConnectBox.IsChecked); // joining zooms is part of the look
                Assert.Equal(2, timeline.Zooms[0].Scale); // the depth went with the preset

                window.UndoButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Pump(() => false, 200);
                Assert.Equal(plain, window.Look); // all of it, in one step
                Assert.Equal(1.5, timeline.Zooms[0].Scale);
                Assert.Equal(1.5, window.CursorSizeSlider.Value);

                Assert.True(window.RenamePreset("Tutorial", "Clase"));
                Assert.False(window.RenamePreset("Clase", " "));
                window.PresetsPopup.IsOpen = true;
                Pump(() => false, 200);
                Assert.Single(window.PresetRows.Children);
                ShotOf((FrameworkElement)window.PresetsPopup.Child, folder, "editor-presets.png");
                window.PresetsPopup.IsOpen = false;
                Assert.True(window.DeletePreset("clase"));
                Assert.Empty(window.Presets);
                Assert.Equal(Visibility.Visible, window.PresetsEmptyText.Visibility);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo();
                }
                window.Close();
            }
        });
    }

    private static void ShotOf(FrameworkElement element, string? folder, string name)
    {
        element.UpdateLayout();
        if (string.IsNullOrEmpty(folder) || element.ActualWidth < 1)
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var target = new RenderTargetBitmap((int)element.ActualWidth + 8, (int)element.ActualHeight + 8, 96, 96, PixelFormats.Pbgra32);
        target.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using FileStream stream = File.Create(Path.Combine(folder, name));
        encoder.Save(stream);
    }

    // A picture of the window for looking at it: only when the environment variable names a folder.
    [NeedsGpuFact]
    public void The_window_draws_the_timeline_with_pictures_of_the_video()
    {
        string? folder = Environment.GetEnvironmentVariable("ZARPAZO_SCREENSHOTS");
        Sta.Run(() =>
        {
            var window = new VideoEditWindow(_samples.WithSound);
            window.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Zarpazo;component/Theme/Dark.xaml", UriKind.Relative) });
            window.Show();
            try
            {
                Assert.True(Pump(() => window.Timeline != null));
                Assert.True(Pump(() => window.View.ThumbnailCount >= 6), "the blocks should fill with pictures of the video");
                EditTimeline timeline = window.Timeline!;
                timeline.Split(0.8);
                timeline.Split(1.9);
                timeline.Move(2, 0);
                timeline.SetMuted(1, true);
                window.View.SelectedIndex = 1;
                window.View.Playhead = 1.2;
                timeline.AddZoom(new ZoomRegion(0.3, 1.4, 2, 0.7, 0.3));
                Pump(() => false, 500);
                Shot(window, folder, "editor.png");

                window.ZoomTab.IsChecked = true;
                window.Lane.SelectedZoom = 0;
                Pump(() => false, 300);
                System.Windows.Controls.RadioButton[] depths = window.ZoomDepthBox.Children.OfType<System.Windows.Controls.RadioButton>().ToArray();
                Assert.True(depths.Single(d => (string)d.Tag == "2").IsChecked, "the chosen zoom shows how close it goes");
                Shot(window, folder, "editor-zoom-chosen.png");

                depths.Single(d => (string)d.Tag == "2.5").IsChecked = true;
                Assert.Equal(2.5, timeline.Zooms[0].Scale);
            }
            finally
            {
                while (window.Timeline?.CanUndo == true)
                {
                    window.Timeline.Undo(); // with changes, closing would stop to ask whether to discard them
                }
                window.Close();
            }
        });
    }

    private static void Shot(Window window, string? folder, string name)
    {
        window.UpdateLayout();
        if (string.IsNullOrEmpty(folder))
        {
            return;
        }

        Directory.CreateDirectory(folder);
        var visual = (System.Windows.Controls.Grid)window.Content;
        visual.Background = window.Background;
        var target = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using FileStream stream = File.Create(Path.Combine(folder, name));
        encoder.Save(stream);
    }
}
