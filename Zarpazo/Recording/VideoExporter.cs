using System.IO;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Zarpazo.Recording;

/// <summary>Writes an edited video: the pieces of a recording joined in order, with the editing engine that comes with Windows, and the zooms, frame, pointer and crop.</summary>
internal static class VideoExporter
{
    // Windows' editing engine takes ever longer for each piece it joins (60 pieces: 13 s for a 15 s video; 150 did not
    // finish in 2 minutes). Past this many, the pieces are drawn straight from the recording instead.
    private const int MaxJoinedPieces = 10;

    /// <summary>
    /// Writes <paramref name="target"/> with the <paramref name="segments"/> of <paramref name="source"/> one after the other,
    /// and the <paramref name="zooms"/> applied. With nothing to draw and few pieces, Windows' editing engine joins them;
    /// otherwise every picture is drawn straight from the pieces of the recording, encoded once.
    /// </summary>
    /// <param name="progress">Reports 0 to 1 while it works.</param>
    public static async Task ExportAsync(string source, string target, IReadOnlyList<VideoSegment> segments, IReadOnlyList<ZoomRegion> zooms,
        double sourceDuration, IProgress<double>? progress = null) =>
        await ExportAsync(source, target, segments, zooms, sourceDuration, frame: null, progress);

    /// <param name="frame">The frame to show the recording in; null or switched off for none.</param>
    /// <param name="track">The pointer recorded with the video, drawn in <paramref name="cursor"/>'s style; nothing is drawn
    /// without either, or when the recording already has the pointer in its pictures.</param>
    /// <param name="crop">The part of the picture kept; the video takes its size.</param>
    /// <param name="motion">How fast the camera moves into and out of the zooms.</param>
    /// <param name="overlays">The blurs, texts and arrows drawn over the video.</param>
    /// <param name="connectZooms">Whether zooms close to each other are joined (see <see cref="ZoomCamera"/>).</param>
    /// <param name="output">The size, quality and frame rate to write; anything but the default makes the video be drawn again.</param>
    /// <param name="hideKeys">Leaves out the shortcuts recorded in <paramref name="track"/>, which are otherwise drawn.</param>
    /// <param name="aspect">The video's shape; another than the cropped picture's puts it on the frame's background, which shows
    /// even when no frame was chosen (see <see cref="VideoFrameStyle.ForScene"/>).</param>
    public static async Task ExportAsync(string source, string target, IReadOnlyList<VideoSegment> segments, IReadOnlyList<ZoomRegion> zooms,
        double sourceDuration, VideoFrameStyle? frame, IProgress<double>? progress = null, CursorTrack? track = null, CursorStyle? cursor = null,
        VideoCrop crop = default, ZoomMotion motion = ZoomMotion.Smooth, IReadOnlyList<VideoOverlay>? overlays = null, bool connectZooms = true,
        VideoExportOptions? output = null, VideoAspect aspect = VideoAspect.Original, bool followPointer = false, bool motionBlur = false,
        VideoFades fades = default, bool hideKeys = false, CancellationToken cancel = default)
    {
        output ??= VideoExportOptions.Default;
        bool framed = frame is { Enabled: true };
        bool letterboxed = false;
        CropArea? area = null;
        FrameLayout? layout = null;
        if (framed || !crop.IsNone || aspect != VideoAspect.Original)
        {
            // The zooms and the pointer look at points of the recording: into the crop first (see CropArea), then, in a
            // frame, into the scene the camera moves over.
            MediaEncodingProfile size = await MediaEncodingProfile.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(source));
            area = CropArea.For(crop, (int)size.Video.Width & ~1, (int)size.Video.Height & ~1);
            zooms = area.Value.ToCrop(zooms);
            letterboxed = aspect.IsLetterboxed(area.Value.Width, area.Value.Height);
            frame = (frame ?? VideoFrameStyle.Default).ForScene(letterboxed);
            framed = frame.Enabled;
            if (framed)
            {
                (int sceneWidth, int sceneHeight) = aspect.SceneSize(area.Value.Width, area.Value.Height);
                layout = FrameLayout.ForExport(frame, sceneWidth, sceneHeight, area.Value.Width, area.Value.Height);
                zooms = layout.Value.ToScene(zooms);
            }
        }

        var camera = new ZoomCamera(segments, zooms, motion, connectZooms, followPointer ? track?.InScene(area, layout) : null);
        CursorLayer? pointer = CursorLayer.For(track, cursor, segments, area);
        OverlayLayer? drawn = OverlayLayer.For(overlays, segments, area);
        KeyLayer? keys = KeyLayer.For(track, hideKeys, segments);
        bool cropped = area is { IsWhole: false };
        // Windows' editing engine cannot change speed either, nor raise the volume without crackle.
        bool resounded = segments.Any(segment => segment.IsRetimed || segment.Gain != 1);
        if (camera.IsEmpty && !framed && pointer == null && keys == null && drawn == null && !cropped && !resounded && !letterboxed && output.IsDefault && fades.IsNone
            && segments.Count <= MaxJoinedPieces)
        {
            await ExportAsync(source, target, segments, progress, cancel);
            return;
        }

        bool whole = segments.Count == 1 && segments[0].Start <= 0 && segments[0].End >= sourceDuration - 0.001 && !segments[0].Muted && !resounded
            && fades.IsNone; // the fades change the sound too, which only the pieces' way writes again
        await ZoomRenderer.RenderAsync(source, target, camera, frame, progress, pointer, crop, whole ? null : new PlayClock(segments), drawn,
            output, aspect, motionBlur, fades, keys, cancel);
    }

    /// <summary>Writes <paramref name="target"/> with the <paramref name="segments"/> of <paramref name="source"/> one after the other.</summary>
    /// <param name="progress">Reports 0 to 1 while it works.</param>
    /// <exception cref="ArgumentException">There are no pieces, or one is empty or lies outside the video.</exception>
    /// <exception cref="InvalidOperationException">Windows could not make the video.</exception>
    public static async Task ExportAsync(string source, string target, IReadOnlyList<VideoSegment> segments, IProgress<double>? progress = null,
        CancellationToken cancel = default)
    {
        if (segments.Count == 0)
        {
            throw new ArgumentException("There must be at least one part to keep.", nameof(segments));
        }

        StorageFile file = await StorageFile.GetFileFromPathAsync(source);
        var composition = new MediaComposition();
        foreach (VideoSegment segment in segments)
        {
            // A clip of its own for every piece: the same file can be opened as many times as it is used.
            MediaClip clip = await MediaClip.CreateFromFileAsync(file);
            TimeSpan length = clip.OriginalDuration;
            TimeSpan start = TimeSpan.FromSeconds(segment.Start);
            TimeSpan end = TimeSpan.FromTicks(Math.Min(TimeSpan.FromSeconds(segment.End).Ticks, length.Ticks));
            if (start < TimeSpan.Zero || end <= start)
            {
                throw new ArgumentException("Every part to keep must start before it ends, inside the video.", nameof(segments));
            }

            clip.TrimTimeFromStart = start;
            clip.TrimTimeFromEnd = length - end;
            clip.Volume = segment.Muted ? 0 : 1;
            composition.Clips.Add(clip);
        }

        // The same picture size, frame rate and sound settings as the recording, so nothing but the content changes.
        MediaEncodingProfile profile = await MediaEncodingProfile.CreateFromFileAsync(file);
        StorageFolder folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(Path.GetFullPath(target))!);
        cancel.ThrowIfCancellationRequested(); // before the file is made, so nothing is left behind
        StorageFile output = await folder.CreateFileAsync(Path.GetFileName(target), CreationCollisionOption.ReplaceExisting);

        TranscodeFailureReason failure;
        try
        {
            // A save cancelled before it began is not started: cancelling the engine's operation as soon as it is made
            // crashes the app (AccessViolationException inside Cancel, which Register calls at once for a cancelled token).
            cancel.ThrowIfCancellationRequested();
            var operation = composition.RenderToFileAsync(output, MediaTrimmingPreference.Precise, profile);
            operation.Progress = (_, percent) => progress?.Report(percent / 100.0);
            // Cancelled through the operation itself: the await then throws.
            using CancellationTokenRegistration stop = cancel.Register(operation.Cancel);
            failure = await operation;
            cancel.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException)
        {
            TryDelete(output.Path); // half a video is of no use
            throw;
        }
        if (failure != TranscodeFailureReason.None)
        {
            throw new InvalidOperationException($"Windows no pudo guardar el video ({failure}).");
        }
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
