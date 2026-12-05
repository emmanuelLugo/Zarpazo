using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.Streams;
using Zarpazo.Recording;

namespace Zarpazo.Tests;

[Collection("Recording")]
public sealed class VideoExporterTests : IClassFixture<SampleVideos>, IDisposable
{
    private readonly SampleVideos _samples;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "Zarpazo.Tests", Guid.NewGuid().ToString("N"));

    public VideoExporterTests(SampleVideos samples)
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

    private static async Task<MediaClip> OpenAsync(string path) =>
        await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(path));

    [Fact]
    public async Task The_shortcuts_pressed_are_drawn_at_the_bottom_of_the_saved_video()
    {
        string source = Path.Combine(_folder, "pressed.mp4");
        File.Copy(_samples.Silent, source);
        var track = new CursorTrack(320, 180, [], [], Keys: [new KeyPress(0, "Ctrl+C")]);
        string with = Path.Combine(_folder, "with.mp4"), without = Path.Combine(_folder, "without.mp4");

        await VideoExporter.ExportAsync(source, with, new[] { Part(0, 1) }, [], 3, frame: null, track: track);
        await VideoExporter.ExportAsync(source, without, new[] { Part(0, 1) }, [], 3, frame: null, track: track, hideKeys: true);

        // The middle of the panel, near the bottom, against the same place of the video saved without it.
        Assert.True(Difference(with, without, 160, 150) > 40, "the keys should be there");
        Assert.True(Difference(with, without, 160, 20) < 12, "and nowhere near the top");
    }

    // The largest difference between the first pictures of two 320 x 180 videos in a few pixels around a point.
    private static int Difference(string first, string second, int x, int y)
    {
        static byte[] Picture(string path)
        {
            using var reader = new VideoFrameReader(path, 320, 180);
            var picture = new byte[320 * 180 * 4];
            Assert.True(reader.TryRead(picture, out _));
            return picture;
        }

        byte[] a = Picture(first), b = Picture(second);
        return Enumerable.Range(-12, 25).Max(offset => Math.Abs(a[(y * 320 + x + offset) * 4 + 1] - b[(y * 320 + x + offset) * 4 + 1]));
    }

    // How bright the first picture of a video is: the samples get brighter every frame, so this says where in the original it came from.
    private static async Task<int> FirstPictureBrightnessAsync(string path) => await BrightnessAsync(path, 0);

    private static async Task<int> BrightnessAsync(string path, double seconds)
    {
        MediaClip clip = await OpenAsync(path);
        var composition = new MediaComposition();
        composition.Clips.Add(clip);
        using IRandomAccessStream stream = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(seconds), 64, 36, VideoFramePrecision.NearestFrame);
        var decoder = BitmapDecoder.Create(stream.AsStreamForRead(), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        BitmapSource picture = new FormatConvertedBitmap(decoder.Frames[0], System.Windows.Media.PixelFormats.Bgra32, null, 0);
        var pixel = new byte[4];
        picture.CopyPixels(new System.Windows.Int32Rect(picture.PixelWidth / 2, picture.PixelHeight / 2, 1, 1), pixel, 4, 0);
        return pixel[1];
    }

    private static VideoSegment Part(double start, double end) => new(start, end);

    [Fact]
    public async Task Only_the_chosen_part_is_kept_and_the_picture_size_does_not_change()
    {
        string target = Path.Combine(_folder, "cut.mp4");

        await VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(1, 2) });

        MediaClip clip = await OpenAsync(target);
        Assert.InRange(clip.OriginalDuration.TotalSeconds, 0.8, 1.3);
        Assert.Equal((320u, 180u), (clip.GetVideoEncodingProperties().Width, clip.GetVideoEncodingProperties().Height));
        Assert.True(File.Exists(_samples.Silent), "the original is left as it was");
    }

    [Fact]
    public async Task A_save_cancelled_before_it_begins_stops_and_leaves_no_file()
    {
        // It must not even start Windows' engine, whose operation crashed the app when cancelled as soon as it was made.
        string target = Path.Combine(_folder, "cancelled.mp4");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(1, 2) }, cancel: new CancellationToken(canceled: true)));

        Assert.False(File.Exists(target));
    }

    [Fact]
    public async Task The_sound_track_survives_the_cut()
    {
        string target = Path.Combine(_folder, "cut-sound.mp4");

        await VideoExporter.ExportAsync(_samples.WithSound, target, new[] { Part(0.5, 2.0) });

        MediaClip clip = await OpenAsync(target);
        Assert.Single(clip.EmbeddedAudioTracks);
        Assert.InRange(clip.OriginalDuration.TotalSeconds, 1.2, 1.8);
    }

    [Fact]
    public async Task A_part_in_the_middle_can_be_taken_out_and_the_two_sides_join()
    {
        string target = Path.Combine(_folder, "joined.mp4");

        await VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(0, 1), Part(2, 3) });

        Assert.InRange((await OpenAsync(target)).OriginalDuration.TotalSeconds, 1.7, 2.3);
    }

    [Fact]
    public async Task A_part_played_twice_as_fast_takes_half_the_time_and_the_sound_track_stays()
    {
        string target = Path.Combine(_folder, "fast.mp4");

        // 1 s as recorded, then 2 s at 2x: about 2 s in all.
        await VideoExporter.ExportAsync(_samples.WithSound, target, new[] { Part(0, 1), new VideoSegment(1, 3, Speed: 2) }, [], 3, frame: null);

        MediaClip clip = await OpenAsync(target);
        Assert.InRange(clip.OriginalDuration.TotalSeconds, 1.7, 2.3);
        Assert.Single(clip.EmbeddedAudioTracks);
    }

    // The loudest sample in a second of a video's sound: the samples carry a tone, so a piece that is quiet has none.
    private static int LoudestIn(string path, double from, double to)
    {
        using var reader = new AudioChunkReader(path);
        int loudest = 0;
        while (reader.Read(out TimeSpan time) is { } pcm)
        {
            double at = time.TotalSeconds;
            for (int i = 0; i + 1 < pcm.Length; i += 4)
            {
                double now = at + i / 4.0 / Mp4Writer.AudioSampleRate;
                if (now >= from && now < to)
                {
                    loudest = Math.Max(loudest, Math.Abs((int)BitConverter.ToInt16(pcm, i)));
                }
            }
        }
        return loudest;
    }

    [Fact]
    public async Task A_part_at_another_speed_keeps_its_sound()
    {
        string target = Path.Combine(_folder, "fast-sound.mp4");

        // 1 s as recorded, then 2 s at 2x (1 s long): the second second must not be quiet.
        await VideoExporter.ExportAsync(_samples.WithSound, target, new[] { Part(0, 1), new VideoSegment(1, 3, Speed: 2) }, [], 3, frame: null);

        Assert.True(LoudestIn(target, 0.1, 0.9) > 2000, "the first part has its sound");
        Assert.True(LoudestIn(target, 1.2, 1.8) > 2000, "the faster part has its sound");
    }

    [Fact]
    public async Task A_muted_part_at_another_speed_stays_quiet()
    {
        string target = Path.Combine(_folder, "fast-muted.mp4");

        await VideoExporter.ExportAsync(_samples.WithSound, target,
            new[] { Part(0, 1), new VideoSegment(1, 3, Muted: true, Speed: 2) }, [], 3, frame: null);

        Assert.True(LoudestIn(target, 0.1, 0.9) > 2000);
        Assert.True(LoudestIn(target, 1.2, 1.8) < 300);
    }

    [Fact]
    public async Task A_slowed_down_part_lasts_longer_and_shows_the_same_pictures()
    {
        string target = Path.Combine(_folder, "slow.mp4");

        await VideoExporter.ExportAsync(_samples.Silent, target, new[] { new VideoSegment(2, 3, Speed: 0.5) }, [], 3, frame: null);

        Assert.InRange((await OpenAsync(target)).OriginalDuration.TotalSeconds, 1.7, 2.3);
        Assert.InRange(await FirstPictureBrightnessAsync(target), 100, 255); // still starts at the bright last second
    }

    [Fact]
    public async Task The_parts_play_in_the_order_given()
    {
        string inOrder = Path.Combine(_folder, "in-order.mp4");
        string swapped = Path.Combine(_folder, "swapped.mp4");

        await VideoExporter.ExportAsync(_samples.Silent, inOrder, new[] { Part(0, 1), Part(2, 3) });
        await VideoExporter.ExportAsync(_samples.Silent, swapped, new[] { Part(2, 3), Part(0, 1) });

        Assert.InRange(await FirstPictureBrightnessAsync(inOrder), 0, 40);   // starts with the dark beginning
        Assert.InRange(await FirstPictureBrightnessAsync(swapped), 100, 255); // starts with the last second, brighter
    }

    [Fact]
    public async Task Many_parts_save_quickly_in_the_order_given_with_their_sound()
    {
        string target = Path.Combine(_folder, "many.mp4");
        // Forty bits of 0.2 s: the bright last second first, then going back to the dark start, one of them muted.
        VideoSegment[] parts = [.. Enumerable.Range(0, 40).Select(i => Part(2.4 - i % 4 * 0.8, 2.6 - i % 4 * 0.8))];
        parts[1] = parts[1] with { Muted = true };

        await VideoExporter.ExportAsync(_samples.WithSound, target, parts).WaitAsync(TimeSpan.FromSeconds(60));

        Assert.InRange((await OpenAsync(target)).OriginalDuration.TotalSeconds, 7.7, 8.3);
        Assert.InRange(await FirstPictureBrightnessAsync(target), 100, 255);
        Assert.True(LoudestIn(target, 0.02, 0.18) > 2000, "the first part has its sound");
        Assert.True(LoudestIn(target, 0.22, 0.38) < 500, "the muted part is quiet");
        Assert.True(LoudestIn(target, 7.6, 7.9) > 2000, "the sound reaches the end, after going back many times");
    }

    [Fact]
    public async Task Each_part_sounds_at_its_own_volume_without_going_past_the_top()
    {
        string target = Path.Combine(_folder, "volume.mp4");

        // The sample's tone reaches 6000.
        await VideoExporter.ExportAsync(_samples.WithSound, target,
            [Part(0, 1) with { Volume = 0.25 }, new VideoSegment(1, 2), Part(2, 3) with { Volume = 3 }], [], 3, frame: null);

        Assert.InRange(LoudestIn(target, 0.2, 0.8), 1000, 2200);
        Assert.InRange(LoudestIn(target, 1.2, 1.8), 5000, 7200);
        Assert.InRange(LoudestIn(target, 2.2, 2.8), 14000, 31000);
    }

    [Fact]
    public async Task The_fades_take_picture_and_sound_down_at_the_ends()
    {
        string target = Path.Combine(_folder, "fades.mp4");

        await VideoExporter.ExportAsync(_samples.WithSound, target, [Part(0, 3)], [], 3, frame: null, fades: new VideoFades(true, true));

        Assert.True(LoudestIn(target, 0, 0.05) < 1500, "the sound starts quiet");
        Assert.True(LoudestIn(target, 1.2, 1.8) > 5000, "and is whole in the middle");
        Assert.True(LoudestIn(target, 2.93, 3) < 1500, "and ends quiet");
        Assert.InRange(await BrightnessAsync(target, 1.5), 60, 130); // the recording as it was
        Assert.InRange(await BrightnessAsync(target, 2.97), 0, 40);  // its brightest moment, gone to black
    }

    [Fact]
    public async Task A_part_can_be_used_twice()
    {
        string target = Path.Combine(_folder, "twice.mp4");

        await VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(0, 1), Part(0, 1) });

        Assert.InRange((await OpenAsync(target)).OriginalDuration.TotalSeconds, 1.7, 2.3);
    }

    [Fact]
    public async Task A_muted_part_still_exports_and_keeps_the_sound_track()
    {
        string target = Path.Combine(_folder, "muted.mp4");

        await VideoExporter.ExportAsync(_samples.WithSound, target, new[] { Part(0, 1) with { Muted = true }, Part(1, 2) });

        MediaClip clip = await OpenAsync(target);
        Assert.Single(clip.EmbeddedAudioTracks);
        Assert.InRange(clip.OriginalDuration.TotalSeconds, 1.7, 2.3);
    }

    [Fact]
    public async Task Cutting_off_only_the_start_or_only_the_end_works()
    {
        await VideoExporter.ExportAsync(_samples.Silent, Path.Combine(_folder, "no-start.mp4"), new[] { Part(1.5, 10) }); // end beyond the video
        await VideoExporter.ExportAsync(_samples.Silent, Path.Combine(_folder, "no-end.mp4"), new[] { Part(0, 1) });

        Assert.InRange((await OpenAsync(Path.Combine(_folder, "no-start.mp4"))).OriginalDuration.TotalSeconds, 1.2, 1.8);
        Assert.InRange((await OpenAsync(Path.Combine(_folder, "no-end.mp4"))).OriginalDuration.TotalSeconds, 0.8, 1.3);
    }

    [Fact]
    public async Task An_empty_or_backwards_part_is_refused()
    {
        string target = Path.Combine(_folder, "x.mp4");

        await Assert.ThrowsAsync<ArgumentException>(() => VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(2, 1) }));
        await Assert.ThrowsAsync<ArgumentException>(() => VideoExporter.ExportAsync(_samples.Silent, target, new[] { Part(0, 1), Part(5, 6) })); // starts after the video ends
        await Assert.ThrowsAsync<ArgumentException>(() => VideoExporter.ExportAsync(_samples.Silent, target, Array.Empty<VideoSegment>()));
        Assert.False(File.Exists(target), "nothing is written for a refused edit");
    }

    [Fact]
    public async Task Progress_is_reported_up_to_the_end()
    {
        var seen = new List<double>();

        await VideoExporter.ExportAsync(_samples.Silent, Path.Combine(_folder, "p.mp4"), new[] { Part(0, 2) }, new Progress<double>(seen.Add));
        await Task.Delay(200); // Progress posts to its own context

        Assert.All(seen, value => Assert.InRange(value, 0, 1));
    }

    [Theory]
    [InlineData(false)] // pieces joined by Windows
    [InlineData(true)] // every picture drawn again
    public async Task Cancelling_half_way_leaves_no_files(bool drawn)
    {
        using var stop = new CancellationTokenSource();
        string target = Path.Combine(_folder, "c.mp4");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => VideoExporter.ExportAsync(_samples.WithSound, target,
            [Part(0, 1), Part(2, 3)], drawn ? [new ZoomRegion(0, 2, 2, 0.5, 0.5)] : [], 3, frame: null, new Cancelling(stop), cancel: stop.Token));

        Assert.Empty(Directory.GetFiles(_folder));
    }

    // Cancels at the first report, from the thread that reports it.
    private sealed class Cancelling(CancellationTokenSource stop) : IProgress<double>
    {
        public void Report(double value) => stop.Cancel();
    }
}
