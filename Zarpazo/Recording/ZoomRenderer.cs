using System.IO;
using System.Runtime.InteropServices;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace Zarpazo.Recording;

/// <summary>
/// Writes a video again with the zooms applied: every picture is decoded, the part the camera shows is stretched to the full
/// size, and the result is encoded with the frame rate and sound of the original, at its size or the crop's.
/// </summary>
internal static class ZoomRenderer
{
    private const double MinBitsPerPixel = 0.15;
    private const int MinFramesPerSecond = 30;

    private static readonly int[] StandardRates = [10, 12, 15, 20, 24, 25, 30, 48, 50, 60];

    /// <param name="camera">What each moment of <paramref name="source"/> shows; its times are the source's.</param>
    /// <param name="progress">Reports 0 to 1 while it works.</param>
    /// <exception cref="InvalidOperationException">Windows could not read or write the video.</exception>
    public static async Task RenderAsync(string source, string target, ZoomCamera camera, IProgress<double>? progress = null) =>
        await RenderAsync(source, target, camera, frame: null, progress);

    /// <param name="frame">The frame to put the recording in, with its camera's times and points in the scene; null for none.</param>
    /// <param name="cursor">The pointer to draw over every picture; null for none.</param>
    /// <param name="crop">The part of each picture that is kept; the video takes its size. The camera's views and the
    /// frame are then in shares of the cropped picture (see <see cref="CropArea"/>).</param>
    /// <param name="clock">When the video is made of pieces of <paramref name="source"/> (cut, moved, at another speed): which moment
    /// of it each moment of the result shows. The camera and the pointer are then on the result's clock, and the sound follows
    /// the same pieces. Null plays the source as it is.</param>
    /// <param name="overlays">The blurs, texts and arrows to draw over every picture, under the pointer; null for none.</param>
    /// <param name="output">The size, quality and frame rate to write; null for the recording's own (see <see cref="VideoExportOptions"/>).
    /// Everything above is worked out at the picture's own size, and the result is made smaller at the end.</param>
    /// <param name="keys">The shortcuts to draw over every picture, over the pointer; null for none.</param>
    /// <param name="stop">Cancels the work: nothing is left at the target and <see cref="OperationCanceledException"/> is thrown.</param>
    /// <param name="aspect">The video's shape (see <see cref="VideoAspect"/>); another than the cropped picture's puts it in the middle
    /// of a canvas of that shape, on the frame's background (with no frame chosen, only the background).</param>
    public static async Task RenderAsync(string source, string target, ZoomCamera camera, VideoFrameStyle? frame, IProgress<double>? progress = null,
        CursorLayer? cursor = null, VideoCrop crop = default, PlayClock? clock = null, OverlayLayer? overlays = null, VideoExportOptions? output = null,
        VideoAspect aspect = VideoAspect.Original, bool motionBlur = false, VideoFades fades = default, KeyLayer? keys = null,
        CancellationToken stop = default)
    {
        stop.ThrowIfCancellationRequested();
        output ??= VideoExportOptions.Default;
        StorageFile file = await StorageFile.GetFileFromPathAsync(source);
        MediaEncodingProfile profile = await MediaEncodingProfile.CreateFromFileAsync(file);
        Windows.Storage.FileProperties.VideoProperties info = await file.Properties.GetVideoPropertiesAsync();
        int sourceWidth = (int)profile.Video.Width & ~1;
        int sourceHeight = (int)profile.Video.Height & ~1;
        CropArea area = CropArea.For(crop, sourceWidth, sourceHeight);
        // The scene is the video: the cropped picture's own size, or a canvas of another shape that it sits in.
        (int width, int height) = aspect.SceneSize(area.Width, area.Height);
        frame = (frame ?? VideoFrameStyle.Default).ForScene(aspect.IsLetterboxed(area.Width, area.Height));
        // In a frame the scene grows so the recording keeps its own pixels, with the frame around it.
        FrameLayout? layout = frame.Enabled ? FrameLayout.ForExport(frame, width, height, area.Width, area.Height) : null;
        if (layout is { } grown)
        {
            (width, height) = (grown.Width, grown.Height);
        }
        double recordedRate = VideoFrameReader.RecordedFrameRate(source)
            ?? profile.Video.FrameRate.Numerator / (double)Math.Max(1u, profile.Video.FrameRate.Denominator);
        // Recordings stamp their pictures in whole milliseconds (gaps of 33 and 34 ms make 29.4), so the rate is taken as the
        // nearest usual one.
        // Never fewer than 30: the camera moves every picture, so even over a recording with few pictures it glides.
        int recordedFps = Math.Max(MinFramesPerSecond, StandardRates.MinBy(rate => Math.Abs(rate - recordedRate)));
        // A higher rate than the recording's is not made up (the same pictures twice would only weigh more).
        int fps = output.Fps > 0 ? Math.Min(output.Fps, recordedFps) : recordedFps;
        (int outWidth, int outHeight) = output.SizeFor(width, height);
        bool shrunk = outWidth != width || outHeight != height;
        bool withAudio = profile.Audio != null;
        double duration = Math.Max(0.1, clock?.Duration ?? info.Duration.TotalSeconds);
        // At least the quality of the original, and never less than about 9 Mbps at 1080p: while the camera moves every pixel
        // changes, and at the 2 Mbps a mostly still screen recording gets, the zoom came out soft and blocky.
        double bitsPerPixel = Math.Clamp(profile.Video.Bitrate / ((double)sourceWidth * sourceHeight * recordedFps), MinBitsPerPixel, 0.5) * output.QualityFactor;

        FrameCompositor? compositor = null;
        if (layout != null)
        {
            System.Windows.Media.Color? border = frame.BorderWidth > 0 && FrameBackground.TryHex(frame.BorderColor, out System.Windows.Media.Color line) ? line : null;
            compositor = new FrameCompositor(layout.Value, FrameBackdrop.Render(frame, layout.Value), sourceWidth, sourceHeight, area.Pixels,
                FrameBackdrop.RenderBar(frame, layout.Value), border);
        }

        var writer = new Mp4Writer(target, outWidth, outHeight, fps, withAudio, bitsPerPixel, live: false, output.EncoderQuality);
        writer.Start();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stop);
        Exception? failure = null;

        // Pictures and sound are read by two readers side by side: the encoder takes them in time order, and a file can store
        // a second of one before the other, so one reader feeding both could wait for room that never comes.
        Task video = Task.Run(async () =>
        {
            FrameReadAhead? reader = null;
            try
            {
                // The recording's pictures are not evenly spaced (a 1080p screen takes about as long to copy as there is time
                // for each picture, so some come late), and a camera moved by their times moved in uneven steps. The result
                // has a picture exactly every 1/fps seconds instead: the camera where it is at that instant, over the latest
                // recorded picture.
                // The next pictures are decoded on another thread while this one draws the current one.
                byte[]? full = shrunk ? new byte[width * height * 4] : null;
                byte[]? sharp = motionBlur ? new byte[width * height * 4] : null; // a picture the camera moves in, before it is smeared
                byte[] current = [], next = [];
                TimeSpan currentTime = default, nextTime = default;
                bool hasNext = false;
                // The reader only goes forwards: for a piece from further back (moved or repeated) it starts again.
                // shortcut: decodes everything up to there each time; seek instead if long videos get many pieces moved around.
                bool Open()
                {
                    reader?.Dispose();
                    reader = new FrameReadAhead(source, sourceWidth, sourceHeight);
                    if (!reader.TryTake(out current, out currentTime))
                    {
                        return false;
                    }
                    hasNext = reader.TryTake(out next, out nextTime);
                    return true;
                }
                if (!Open())
                {
                    return;
                }
                double frame = 1.0 / fps;
                double previous = 0; // the moment of the source shown before
                for (long n = 0; ; n++)
                {
                    double t = n * frame;
                    if (clock != null && t >= clock.Duration)
                    {
                        break;
                    }
                    double at = clock?.ToInput(t) ?? t; // the moment of the source to show
                    if (at < previous && currentTime.TotalSeconds > at + frame / 2 && !Open())
                    {
                        break;
                    }
                    previous = at;
                    while (hasNext && nextTime.TotalSeconds <= at + frame / 2)
                    {
                        cancel.Token.ThrowIfCancellationRequested(); // skipping over a long cut takes a while
                        reader!.Give(current);
                        current = next;
                        currentTime = nextTime;
                        hasNext = reader.TryTake(out next, out nextTime);
                    }
                    if (clock == null && !hasNext && at >= currentTime.TotalSeconds + frame / 2)
                    {
                        break; // the last recorded picture has had its time on screen
                    }

                    byte[] picture = writer.RentPicture();
                    byte[] canvas = full ?? picture; // drawn at the picture's own size, then made smaller into the writer's
                    ZoomView view = camera.ViewAt(t);
                    ZoomView before = view, after = view; // where the camera is as the shutter opens and closes
                    int smear = 1;
                    if (sharp != null)
                    {
                        before = camera.ViewAt(t - MotionBlur.ShutterSeconds / 2);
                        after = camera.ViewAt(t + MotionBlur.ShutterSeconds / 2);
                        smear = MotionBlur.Samples(MotionBlur.Travel(before, after, width, height));
                    }
                    byte[] scene = smear > 1 ? sharp! : canvas;
                    if (compositor != null)
                    {
                        compositor.Render(current, scene, view);
                    }
                    else
                    {
                        ZoomResampler.Render(current, sourceWidth, sourceHeight, area.Pixels, scene, width, height, view);
                    }
                    overlays?.Draw(scene, width, height, t, view, layout);
                    if (smear > 1)
                    {
                        MotionBlur.Camera(scene, canvas, width, height, before, view, after, smear);
                    }
                    (ZoomView, ZoomView)? pointerShutter = sharp == null ? null
                        : (camera.ViewAt(t - MotionBlur.PointerShutterSeconds / 2), camera.ViewAt(t + MotionBlur.PointerShutterSeconds / 2));
                    cursor?.Draw(canvas, width, height, t, view, layout, pointerShutter);
                    keys?.Draw(canvas, width, height, t);
                    VideoFades.Darken(canvas, fades.At(t, duration - frame)); // the last picture is the black one
                    if (full != null)
                    {
                        PictureShrinker.Shrink(full, width, height, picture, outWidth, outHeight);
                    }
                    await writer.AddVideoAsync(picture, TimeSpan.FromSeconds(t), cancel.Token);
                    progress?.Report(Math.Clamp(t / duration, 0, 1));
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped from outside or by the other reader: ends quietly, so the encoder is still finished below.
            }
            catch (Exception ex)
            {
                Interlocked.CompareExchange(ref failure, ex, null);
                cancel.Cancel();
            }
            finally
            {
                reader?.Dispose();
            }
        });

        Task sound = !withAudio ? Task.CompletedTask : Task.Run(async () =>
        {
            try
            {
                if (clock != null)
                {
                    await WriteEditedSoundAsync(source, clock, new SoundLine(writer, cancel.Token, fades, clock.Duration), cancel.Token);
                    return;
                }
                using var reader = new AudioChunkReader(source);
                while (reader.Read(out TimeSpan time) is { } pcm)
                {
                    await writer.AddAudioAsync(pcm, TimeSpan.FromSeconds(Math.Max(0, time.TotalSeconds)), cancel.Token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped from outside or by the other reader: ends quietly, so the encoder is still finished below.
            }
            catch (Exception ex)
            {
                Interlocked.CompareExchange(ref failure, ex, null);
                cancel.Cancel();
            }
        });

        // If the encoder fails it stops taking pictures, and the readers would wait for room for ever.
        Task read = Task.WhenAll(video, sound);
        if (await Task.WhenAny(read, writer.Encoding!) != read)
        {
            cancel.Cancel();
            await read;
        }
        try
        {
            await writer.FinishAsync();
        }
        catch (Exception ex) when (failure == null && ex is not OutOfMemoryException)
        {
            failure = ex;
        }

        if (stop.IsCancellationRequested)
        {
            TryDelete(target);
            stop.ThrowIfCancellationRequested();
        }
        if (failure != null)
        {
            TryDelete(target);
            string reason = failure is COMException com ? $"0x{com.HResult:X8}" : failure.Message;
            throw new InvalidOperationException($"Windows no pudo aplicar el zoom al video ({reason}).", failure);
        }
        progress?.Report(1);
    }

    /// <summary>
    /// Writes the sound of the pieces of the recording on the finished video's clock: each at its own place, the faster or
    /// slower ones stretched to their new length without changing their pitch, each at its volume, and quiet where a piece is muted.
    /// </summary>
    private static async Task WriteEditedSoundAsync(string source, PlayClock clock, SoundLine line, CancellationToken cancel)
    {
        const int BytesPerFrame = Mp4Writer.AudioChannels * 2;
        const double Rate = Mp4Writer.AudioSampleRate;
        AudioChunkReader? reader = null;
        byte[]? pcm = null; // read and not used up: the next piece may need the rest of it
        double at = 0; // where it starts in the recording
        double passed = 0; // where the sound read and let go ends
        try
        {
            for (int index = 0; index < clock.Count; index++)
            {
                VideoSegment piece = clock.Piece(index);
                if (piece.Muted)
                {
                    continue; // quiet: filled in when the next sound is written
                }
                // The reader only goes forwards: for a piece from further back it starts again.
                if (reader == null || piece.Start < (pcm != null ? at : passed) - 0.001)
                {
                    reader?.Dispose();
                    reader = new AudioChunkReader(source);
                    pcm = null;
                    passed = 0;
                }

                TimeStretcher? stretcher = piece.IsRetimed ? new TimeStretcher(piece.Rate) : null;
                long stretched = 0; // samples of stretched sound written for this piece
                var volume = new VolumeChange(piece.Gain);
                async Task WriteStretchedAsync(byte[] sound)
                {
                    if (sound.Length > 0)
                    {
                        await line.AddAsync(sound, clock.PlayStart(index) + stretched / Rate);
                        stretched += sound.Length / BytesPerFrame;
                    }
                }

                while (true)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (pcm == null)
                    {
                        if ((pcm = reader.Read(out TimeSpan time)) == null)
                        {
                            break;
                        }
                        at = Math.Max(0, time.TotalSeconds);
                    }

                    // The part of this stretch of sound that falls inside the piece.
                    int frames = pcm.Length / BytesPerFrame;
                    double end = at + frames / Rate;
                    int from = (int)Math.Clamp(Math.Round((piece.Start - at) * Rate), 0, frames);
                    int to = (int)Math.Clamp(Math.Round((piece.End - at) * Rate), 0, frames);
                    if (to > from)
                    {
                        byte[] part = volume.Apply(from == 0 && to == frames ? pcm : pcm[(from * BytesPerFrame)..(to * BytesPerFrame)]);
                        if (stretcher != null)
                        {
                            await WriteStretchedAsync(stretcher.Process(part));
                        }
                        else
                        {
                            await line.AddAsync(part, clock.PlayStart(index) + piece.ToPlay(at + from / Rate));
                        }
                    }
                    if (end > piece.End)
                    {
                        break;
                    }
                    passed = end;
                    pcm = null;
                }
                if (stretcher != null)
                {
                    await WriteStretchedAsync(stretcher.Flush());
                }
            }
        }
        finally
        {
            reader?.Dispose();
        }
        await line.FillToAsync(clock.Duration);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
