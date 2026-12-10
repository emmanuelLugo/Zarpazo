using System.Text.Json.Serialization;
using Zarpazo.Shell;
using Zarpazo.Theme;

namespace Zarpazo.Settings;

/// <summary>What the person can change. Plain values, so the file is easy to read and to edit by hand.</summary>
internal sealed class AppSettings
{
    public const string DefaultColor = "#E53935";
    public const double DefaultThickness = 4;
    public const int DefaultHistoryLimit = 100;
    public const int DefaultJpegQuality = 92;

    /// <summary>The JPG qualities the settings window offers.</summary>
    public static readonly int[] JpegQualityChoices = [60, 75, 85, 92, 100];

    /// <summary>The countdowns the settings window offers.</summary>
    public static readonly int[] CountdownChoices = [0, 3, 5];

    /// <summary>The sound offsets the settings window offers, in milliseconds.</summary>
    public static readonly int[] AudioOffsetChoices = [-200, -100, -50, 0, 50, 100, 200];

    public uint HotKeyModifiers { get; set; } = HotKeyBinding.Default.Modifiers;
    public uint HotKeyVirtualKey { get; set; } = HotKeyBinding.Default.VirtualKey;
    public uint RecordHotKeyModifiers { get; set; } = HotKeyBinding.DefaultRecord.Modifiers;
    public uint RecordHotKeyVirtualKey { get; set; } = HotKeyBinding.DefaultRecord.VirtualKey;
    public uint GroupHotKeyModifiers { get; set; } = HotKeyBinding.DefaultGroup.Modifiers;
    public uint GroupHotKeyVirtualKey { get; set; } = HotKeyBinding.DefaultGroup.VirtualKey;

    /// <summary>The group shortcut copies the captures joined into one image, not as separate files.</summary>
    public bool GroupCopyAsOneImage { get; set; }

    /// <summary>Each capture of a group of two or more gets its number in the corner when copied.</summary>
    public bool GroupNumbering { get; set; } = true;

    public bool CopyAsFile { get; set; } = true;

    /// <summary>A short notice in the corner after a capture is copied or saved.</summary>
    public bool NotifyOnCapture { get; set; } = true;

    /// <summary>While choosing the area, a magnifier with the screen position and the color follows the cursor.</summary>
    public bool ShowMagnifier { get; set; } = true;

    /// <summary>How many times the tip about sizing with the mouse wheel was shown. It stops after a few, or once the wheel is used.</summary>
    public int WheelHintsShown { get; set; }

    /// <summary>"system", "light" or "dark": the colours of the windows. "system" follows Windows.</summary>
    public string Appearance { get; set; } = "system";

    [JsonIgnore]
    internal ThemeMode AppearanceMode
    {
        get => Appearance?.ToLowerInvariant() switch { "light" => ThemeMode.Light, "dark" => ThemeMode.Dark, _ => ThemeMode.System };
        set => Appearance = value switch { ThemeMode.Light => "light", ThemeMode.Dark => "dark", _ => "system" };
    }

    /// <summary>Look on GitHub, once a day, for a newer version. Nothing is installed without being asked.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>When the last successful look for updates was (UTC); the next one waits a day after it.</summary>
    public DateTime LastUpdateCheck { get; set; } = DateTime.MinValue;

    /// <summary>The version the person was last told about, so the notice doesn't repeat every day.</summary>
    public string UpdateNotifiedVersion { get; set; } = "";

    /// <summary>Download a newer version as soon as it is found, so installing it later takes one click.</summary>
    public bool DownloadUpdatesInBackground { get; set; } = true;

    /// <summary>The tag of a version already downloaded and checked, waiting to be installed. Empty when there is none.</summary>
    public string PendingUpdateTag { get; set; } = "";

    /// <summary>The published SHA-256 of that download, to check it again right before it is run.</summary>
    public string PendingUpdateSha256 { get; set; } = "";

    /// <summary>The published size in bytes of that download.</summary>
    public long PendingUpdateSize { get; set; }

    /// <summary>The version that ran last time, so a start on a newer one can say what happened. Empty on a first run.</summary>
    public string LastRunVersion { get; set; } = "";

    /// <summary>The person chose to install the pending update when Zarpazo is closed, or else the next time it starts.</summary>
    public bool ApplyUpdateOnClose { get; set; }

    /// <summary>Where the Save dialog opens. Empty means the Pictures folder.</summary>
    public string SaveFolder { get; set; } = "";

    /// <summary>"png" or "jpg".</summary>
    public string SaveFormat { get; set; } = "png";

    /// <summary>How much a JPG is compressed: lower is smaller and blurrier. Only matters for JPG.</summary>
    public int JpegQuality { get; set; } = DefaultJpegQuality;

    /// <summary>Keep every copied or saved capture in the history.</summary>
    public bool KeepHistory { get; set; } = true;

    /// <summary>Also save every capture that is copied, and every recording, to <see cref="AutoSaveFolder"/> without asking.</summary>
    public bool AutoSave { get; set; }

    /// <summary>Where the automatic saves go. Empty means Pictures\Zarpazo.</summary>
    public string AutoSaveFolder { get; set; } = "";

    /// <summary>The name of automatic saves, with {fecha}, {hora} and {n}; see <see cref="Output.FileNameTemplate"/>.</summary>
    public string FileNameTemplate { get; set; } = Output.FileNameTemplate.Default;

    /// <summary>The last number {n} took; kept between runs so the numbering carries on.</summary>
    public int AutoSaveCounter { get; set; }

    /// <summary>How many captures the history keeps; the oldest are deleted beyond that.</summary>
    public int HistoryLimit { get; set; } = DefaultHistoryLimit;

    /// <summary>The history deletes what is older than this many days; 0 never does. One of <see cref="HistoryMaxAgeChoices"/>.</summary>
    public int HistoryMaxAgeDays { get; set; }

    public static readonly int[] HistoryMaxAgeChoices = [0, 7, 30, 90];

    public bool RememberStyle { get; set; } = true;
    public string Color { get; set; } = DefaultColor;
    public double Thickness { get; set; } = DefaultThickness;

    /// <summary>Put every copied or saved capture on a background. The style is kept between captures.</summary>
    public bool BeautifyEnabled { get; set; }
    public string BeautifyBackground { get; set; } = Output.BeautifyStyle.Default.Background;
    public int BeautifyPadding { get; set; } = Output.BeautifyStyle.Default.Padding;
    public int BeautifyRadius { get; set; } = Output.BeautifyStyle.Default.Radius;
    public bool BeautifyShadow { get; set; } = Output.BeautifyStyle.Default.Shadow;

    /// <summary>"None", "Mac" or "Windows" (see <see cref="Recording.WindowBar"/>).</summary>
    public string BeautifyBar { get; set; } = Output.BeautifyStyle.Default.Bar.ToString();
    public bool BeautifyLightBar { get; set; } = Output.BeautifyStyle.Default.LightBar;

    /// <summary>Zarpazo already took Print Screen from the Snipping Tool once; if the person gives it back, they are only warned.</summary>
    public bool SnippingPrintScreenDisabled { get; set; }

    /// <summary>"gif" or "video"; what the recording panel starts with.</summary>
    public string RecordFormat { get; set; } = "gif";
    public bool RecordMicrophone { get; set; }
    public bool RecordSystemSound { get; set; }
    public bool RecordHighlightCursor { get; set; }
    public bool RecordShowKeys { get; set; }

    /// <summary>The frame of edited videos (see <see cref="Recording.VideoFrameStyle"/>); the last one chosen in the editor.</summary>
    public bool VideoFrameEnabled { get; set; } = Recording.VideoFrameStyle.Default.Enabled;
    public string VideoFrameBackground { get; set; } = Recording.VideoFrameStyle.Default.Background;
    public double VideoFramePadding { get; set; } = Recording.VideoFrameStyle.Default.Padding;
    public double VideoFrameRadius { get; set; } = Recording.VideoFrameStyle.Default.Radius;
    public double VideoFrameShadowStrength { get; set; } = Recording.VideoFrameStyle.Default.Shadow;

    public double VideoFrameBorderWidth { get; set; } = Recording.VideoFrameStyle.Default.BorderWidth;
    public string VideoFrameBorderColor { get; set; } = Recording.VideoFrameStyle.Default.BorderColor;

    /// <summary>"None", "Mac" or "Windows" (see <see cref="Recording.WindowBar"/>).</summary>
    public string VideoFrameBar { get; set; } = Recording.VideoFrameStyle.Default.Bar.ToString();
    public bool VideoFrameLightBar { get; set; } = Recording.VideoFrameStyle.Default.LightBar;

    public double VideoFrameShadowBlur { get; set; } = Recording.VideoFrameStyle.Default.ShadowBlur;
    public double VideoFrameShadowOffset { get; set; } = Recording.VideoFrameStyle.Default.ShadowOffset;
    public string VideoFrameShadowColor { get; set; } = Recording.VideoFrameStyle.Default.ShadowColor;
    public bool VideoFramePaddingBySide { get; set; } = Recording.VideoFrameStyle.Default.PaddingBySide;
    public double VideoFramePaddingTop { get; set; } = Recording.VideoFrameStyle.Default.PaddingTop;
    public double VideoFramePaddingBottom { get; set; } = Recording.VideoFrameStyle.Default.PaddingBottom;
    public double VideoFramePaddingLeft { get; set; } = Recording.VideoFrameStyle.Default.PaddingLeft;
    public double VideoFramePaddingRight { get; set; } = Recording.VideoFrameStyle.Default.PaddingRight;

    [JsonIgnore]
    public Recording.VideoFrameStyle VideoFrame
    {
        get => new Recording.VideoFrameStyle(VideoFrameEnabled, VideoFrameBackground ?? "", VideoFramePadding, VideoFrameRadius, VideoFrameShadowStrength)
        {
            BorderWidth = VideoFrameBorderWidth,
            BorderColor = VideoFrameBorderColor ?? "",
            Bar = Enum.TryParse(VideoFrameBar, out Recording.WindowBar bar) ? bar : Recording.WindowBar.None,
            LightBar = VideoFrameLightBar,
            ShadowBlur = VideoFrameShadowBlur,
            ShadowOffset = VideoFrameShadowOffset,
            ShadowColor = VideoFrameShadowColor ?? "",
            PaddingBySide = VideoFramePaddingBySide,
            PaddingTop = VideoFramePaddingTop,
            PaddingBottom = VideoFramePaddingBottom,
            PaddingLeft = VideoFramePaddingLeft,
            PaddingRight = VideoFramePaddingRight,
        }.Tidied();
        set
        {
            VideoFrameEnabled = value.Enabled;
            VideoFrameBackground = value.Background;
            VideoFramePadding = value.Padding;
            VideoFrameRadius = value.Radius;
            VideoFrameShadowStrength = value.Shadow;
            VideoFrameBorderWidth = value.BorderWidth;
            VideoFrameBorderColor = value.BorderColor;
            VideoFrameBar = value.Bar.ToString();
            VideoFrameLightBar = value.LightBar;
            VideoFrameShadowBlur = value.ShadowBlur;
            VideoFrameShadowOffset = value.ShadowOffset;
            VideoFrameShadowColor = value.ShadowColor;
            VideoFramePaddingBySide = value.PaddingBySide;
            VideoFramePaddingTop = value.PaddingTop;
            VideoFramePaddingBottom = value.PaddingBottom;
            VideoFramePaddingLeft = value.PaddingLeft;
            VideoFramePaddingRight = value.PaddingRight;
        }
    }

    /// <summary>The pointer drawn on videos (see <see cref="Recording.CursorStyle"/>); the last one chosen in the editor.</summary>
    public bool VideoCursorVisible { get; set; } = Recording.CursorStyle.Default.Visible;
    public string VideoCursorShape { get; set; } = Recording.CursorStyle.Default.Shape.ToString();
    public double VideoCursorSize { get; set; } = Recording.CursorStyle.Default.Size;
    public double VideoCursorSmoothing { get; set; } = Recording.CursorStyle.Default.Smoothing;
    public double VideoCursorSway { get; set; } = Recording.CursorStyle.Default.Sway;
    public string VideoCursorClick { get; set; } = Recording.CursorStyle.Default.Click.ToString();
    public bool VideoCursorBounce { get; set; } = Recording.CursorStyle.Default.Bounce;
    public string VideoCursorTint { get; set; } = Recording.CursorStyle.Default.Tint.ToString();
    public bool VideoCursorHideWhenIdle { get; set; } = Recording.CursorStyle.Default.HideWhenIdle;
    public bool VideoCursorHalo { get; set; } = Recording.CursorStyle.Default.Halo;
    public string VideoCursorFill { get; set; } = "";
    public double VideoCursorEdge { get; set; } = Recording.CursorStyle.Default.Edge;
    public bool VideoCursorFocus { get; set; } = Recording.CursorStyle.Default.Focus;

    [JsonIgnore]
    public Recording.CursorStyle VideoCursor
    {
        get => new Recording.CursorStyle(
            VideoCursorVisible,
            Enum.TryParse(VideoCursorShape, out Recording.CursorShape shape) ? shape : Recording.CursorStyle.Default.Shape,
            VideoCursorSize,
            VideoCursorSmoothing,
            VideoCursorSway,
            Enum.TryParse(VideoCursorClick, out Recording.ClickEffect click) ? click : Recording.CursorStyle.Default.Click,
            VideoCursorBounce,
            Enum.TryParse(VideoCursorTint, out Recording.ClickTint tint) ? tint : Recording.CursorStyle.Default.Tint,
            VideoCursorHideWhenIdle,
            VideoCursorHalo,
            Enum.TryParse(VideoCursorFill, out Recording.ClickTint fill) ? fill : null,
            VideoCursorEdge,
            VideoCursorFocus).Tidied();
        set
        {
            VideoCursorVisible = value.Visible;
            VideoCursorShape = value.Shape.ToString();
            VideoCursorSize = value.Size;
            VideoCursorSmoothing = value.Smoothing;
            VideoCursorSway = value.Sway;
            VideoCursorClick = value.Click.ToString();
            VideoCursorBounce = value.Bounce;
            VideoCursorTint = value.Tint.ToString();
            VideoCursorHideWhenIdle = value.HideWhenIdle;
            VideoCursorHalo = value.Halo;
            VideoCursorFill = value.Fill?.ToString() ?? "";
            VideoCursorEdge = value.Edge;
            VideoCursorFocus = value.Focus;
        }
    }

    /// <summary>Open a video in the editor with the zooms of its clicks already placed.</summary>
    public bool AutoZoomOnOpen { get; set; } = true;

    /// <summary>The zooms' style on videos (see <see cref="Recording.ZoomStyle"/>); the last one chosen in the editor.</summary>
    public double VideoZoomDepth { get; set; } = Recording.ZoomStyle.Default.Depth;

    /// <summary>"Smooth" (Suave) or "Focused" (Enfocado).</summary>
    public string VideoZoomMotion { get; set; } = Recording.ZoomStyle.Default.Motion.ToString();

    /// <summary>Whether zooms close to each other are joined (see <see cref="Recording.ZoomStyle.Connect"/>).</summary>
    public bool VideoZoomConnect { get; set; } = Recording.ZoomStyle.Default.Connect;

    /// <summary>Whether the camera follows the pointer while zoomed in (see <see cref="Recording.ZoomStyle.Follow"/>).</summary>
    public bool VideoZoomFollow { get; set; } = Recording.ZoomStyle.Default.Follow;

    /// <summary>Whether fast moves are smeared (see <see cref="Recording.ZoomStyle.Blur"/>).</summary>
    public bool VideoZoomBlur { get; set; } = Recording.ZoomStyle.Default.Blur;

    [JsonIgnore]
    public Recording.ZoomStyle VideoZoom
    {
        get => new Recording.ZoomStyle(
            VideoZoomDepth,
            Enum.TryParse(VideoZoomMotion, out Recording.ZoomMotion motion) ? motion : Recording.ZoomStyle.Default.Motion,
            VideoZoomConnect,
            VideoZoomFollow,
            VideoZoomBlur).Tidied();
        set
        {
            VideoZoomDepth = value.Depth;
            VideoZoomMotion = value.Motion.ToString();
            VideoZoomConnect = value.Connect;
            VideoZoomFollow = value.Follow;
            VideoZoomBlur = value.Blur;
        }
    }

    /// <summary>How big the saved video is: "Original", "High", "Medium" or "Low" (see <see cref="Recording.ExportResolution"/>).</summary>
    public string VideoExportResolution { get; set; } = Recording.VideoExportOptions.Default.Resolution.ToString();

    /// <summary>How much data each picture of the saved video gets: "Light", "Balanced" or "High".</summary>
    public string VideoExportQuality { get; set; } = Recording.VideoExportOptions.Default.Quality.ToString();

    /// <summary>Pictures a second of the saved video; 0 keeps the recording's own.</summary>
    public int VideoExportFps { get; set; } = Recording.VideoExportOptions.Default.Fps;

    /// <summary>How the finished video is written, as chosen last in the editor's Exportar panel.</summary>
    [JsonIgnore]
    public Recording.VideoExportOptions VideoExport
    {
        get => new Recording.VideoExportOptions(
            Enum.TryParse(VideoExportResolution, out Recording.ExportResolution resolution) ? resolution : Recording.VideoExportOptions.Default.Resolution,
            Enum.TryParse(VideoExportQuality, out Recording.ExportQuality quality) ? quality : Recording.VideoExportOptions.Default.Quality,
            VideoExportFps).Tidied();
        set
        {
            VideoExportResolution = value.Resolution.ToString();
            VideoExportQuality = value.Quality.ToString();
            VideoExportFps = value.Fps;
        }
    }

    /// <summary>The frame, pointer and zoom style chosen last, together.</summary>
    [JsonIgnore]
    public Recording.VideoLook VideoLook
    {
        get => new(VideoFrame, VideoCursor, VideoZoom);
        set
        {
            VideoFrame = value.Frame;
            VideoCursor = value.Cursor;
            VideoZoom = value.Zoom;
        }
    }

    /// <summary>The looks saved with a name in the video editor ("Presets"), in the order they were made.</summary>
    public List<Recording.VideoPreset?>? VideoPresets { get; set; } = [];

    [JsonIgnore]
    public IReadOnlyList<Recording.VideoPreset> Presets
    {
        get => Recording.VideoPresetList.Tidy(VideoPresets);
        set => VideoPresets = [.. value];
    }

    /// <summary>How big the pointer is painted into GIF recordings: 1 (as on screen), 1.5 or 2.</summary>
    public double RecordCursorScale { get; set; } = 1;

    /// <summary>Seconds counted down before a recording starts: 0, 3 or 5.</summary>
    public int RecordCountdownSeconds { get; set; } = 3;

    public int GifFramesPerSecond { get; set; } = 12;
    public bool GifDither { get; set; }
    public int GifMaxSeconds { get; set; } = 30;
    public int VideoFramesPerSecond { get; set; } = 30;

    /// <summary>"low", "medium" or "high".</summary>
    public string VideoQuality { get; set; } = "medium";
    public int VideoMaxMinutes { get; set; } = 30;

    [JsonIgnore]
    public Recording.RecordingQuality RecordingQuality
    {
        get => new(
            GifFramesPerSecond,
            GifDither,
            GifMaxSeconds,
            VideoFramesPerSecond,
            VideoQuality switch { "low" => Recording.VideoQuality.Low, "high" => Recording.VideoQuality.High, _ => Recording.VideoQuality.Medium },
            VideoMaxMinutes);
        set
        {
            GifFramesPerSecond = value.GifFramesPerSecond;
            GifDither = value.GifDither;
            GifMaxSeconds = value.GifMaxSeconds;
            VideoFramesPerSecond = value.VideoFramesPerSecond;
            VideoQuality = value.VideoQuality switch { Recording.VideoQuality.Low => "low", Recording.VideoQuality.High => "high", _ => "medium" };
            VideoMaxMinutes = value.VideoMaxMinutes;
        }
    }

    /// <summary>The speakers or headphones "Sonido de Windows" is taken from; empty means the default ones.</summary>
    public string RecordSystemSoundId { get; set; } = "";

    /// <summary>
    /// Milliseconds the sound is moved against the picture in a video: negative plays it earlier, positive later.
    /// For when the sound comes out of step, which depends on the equipment.
    /// </summary>
    public int RecordAudioOffsetMs { get; set; }

    /// <summary>The microphone chosen for videos; empty means the one Windows uses by default.</summary>
    public string RecordMicrophoneId { get; set; } = "";

    [JsonIgnore]
    public Recording.RecordingOptions RecordingOptions
    {
        get => new(RecordFormat == "video" ? Recording.RecordingFormat.Video : Recording.RecordingFormat.Gif, RecordMicrophone, RecordSystemSound, RecordMicrophoneId ?? "", RecordSystemSoundId ?? "",
            RecordHighlightCursor, RecordShowKeys, Math.Clamp(RecordCursorScale, 1, 2));
        set
        {
            RecordFormat = value.Format == Recording.RecordingFormat.Video ? "video" : "gif";
            RecordMicrophone = value.Microphone;
            RecordSystemSound = value.SystemSound;
            RecordMicrophoneId = value.MicrophoneId;
            RecordSystemSoundId = value.SystemSoundId;
            RecordHighlightCursor = value.HighlightCursor;
            RecordShowKeys = value.ShowKeys;
            RecordCursorScale = value.CursorScale;
        }
    }

    [JsonIgnore]
    public Output.BeautifyStyle BeautifyStyle
    {
        get => new(BeautifyBackground, BeautifyPadding, BeautifyRadius, BeautifyShadow)
        {
            Bar = Enum.TryParse(BeautifyBar, out Recording.WindowBar bar) && Enum.IsDefined(bar) ? bar : Recording.WindowBar.None,
            LightBar = BeautifyLightBar,
        };
        set
        {
            BeautifyBackground = value.Background;
            BeautifyPadding = value.Padding;
            BeautifyRadius = value.Radius;
            BeautifyShadow = value.Shadow;
            BeautifyBar = value.Bar.ToString();
            BeautifyLightBar = value.LightBar;
        }
    }

    [JsonIgnore]
    public HotKeyBinding GroupHotKey
    {
        get => new(GroupHotKeyModifiers, GroupHotKeyVirtualKey);
        set
        {
            GroupHotKeyModifiers = value.Modifiers;
            GroupHotKeyVirtualKey = value.VirtualKey;
        }
    }

    [JsonIgnore]
    public HotKeyBinding RecordHotKey
    {
        get => new(RecordHotKeyModifiers, RecordHotKeyVirtualKey);
        set
        {
            RecordHotKeyModifiers = value.Modifiers;
            RecordHotKeyVirtualKey = value.VirtualKey;
        }
    }

    [JsonIgnore]
    public HotKeyBinding HotKey
    {
        get => new(HotKeyModifiers, HotKeyVirtualKey);
        set
        {
            HotKeyModifiers = value.Modifiers;
            HotKeyVirtualKey = value.VirtualKey;
        }
    }

    /// <summary>The file can be edited by hand, so values that would break something fall back to the defaults.</summary>
    public void Normalize()
    {
        if (!HotKey.IsAcceptable)
        {
            HotKey = HotKeyBinding.Default;
        }
        if (!RecordHotKey.IsAcceptable || RecordHotKey == HotKey)
        {
            RecordHotKey = HotKeyBinding.DefaultRecord; // unusable, or the same key as the capture shortcut
            if (RecordHotKey == HotKey)
            {
                HotKey = HotKeyBinding.Default; // the capture shortcut was set to the default recording one: it gives way
            }
        }
        if (!GroupHotKey.IsAcceptable || GroupHotKey == HotKey || GroupHotKey == RecordHotKey)
        {
            GroupHotKey = HotKeyBinding.DefaultGroup; // unusable, or the same key as another shortcut
        }
        AppearanceMode = AppearanceMode; // anything that isn't light or dark becomes "system"
        SaveFormat = SaveFormat?.ToLowerInvariant() == "jpg" ? "jpg" : "png";
        SaveFolder ??= "";
        UpdateNotifiedVersion ??= "";
        LastRunVersion ??= "";
        PendingUpdateTag ??= "";
        PendingUpdateSha256 ??= "";
        PendingUpdateSize = Math.Max(0, PendingUpdateSize);
        if (!HistoryMaxAgeChoices.Contains(HistoryMaxAgeDays))
        {
            HistoryMaxAgeDays = 0; // edited by hand to something the window can not show: keep everything
        }
        if (HistoryLimit < 1)
        {
            HistoryLimit = DefaultHistoryLimit;
        }
        Color ??= DefaultColor;
        AutoSaveFolder ??= "";
        if (string.IsNullOrWhiteSpace(FileNameTemplate))
        {
            FileNameTemplate = Output.FileNameTemplate.Default;
        }
        AutoSaveCounter = Math.Max(0, AutoSaveCounter);
        JpegQuality = Recording.RecordingQuality.Nearest(JpegQuality, JpegQualityChoices);
        VideoQuality = VideoQuality?.ToLowerInvariant() is "low" or "high" ? VideoQuality.ToLowerInvariant() : "medium";
        RecordingQuality = RecordingQuality with
        {
            GifFramesPerSecond = Recording.RecordingQuality.Nearest(GifFramesPerSecond, Recording.RecordingQuality.GifFramesPerSecondChoices),
            GifMaxSeconds = Recording.RecordingQuality.Nearest(GifMaxSeconds, Recording.RecordingQuality.GifMaxSecondsChoices),
            VideoFramesPerSecond = Recording.RecordingQuality.Nearest(VideoFramesPerSecond, Recording.RecordingQuality.VideoFramesPerSecondChoices),
            VideoMaxMinutes = Recording.RecordingQuality.Nearest(VideoMaxMinutes, Recording.RecordingQuality.VideoMaxMinutesChoices),
        };
        RecordFormat = RecordFormat?.ToLowerInvariant() == "video" ? "video" : "gif";
        VideoPresets = [.. Recording.VideoPresetList.Tidy(VideoPresets)]; // edited by hand: empty entries, repeated names, odd values
        RecordCountdownSeconds = CountdownChoices.MinBy(choice => Math.Abs(choice - RecordCountdownSeconds));
        RecordAudioOffsetMs = AudioOffsetChoices.MinBy(choice => Math.Abs(choice - RecordAudioOffsetMs));
        BeautifyStyle = new Output.BeautifyStyle(
            Output.BeautifyBackground.Find(BeautifyBackground).Key,
            Output.BeautifyStyle.Nearest(BeautifyPadding, Output.BeautifyStyle.PaddingChoices),
            Output.BeautifyStyle.Nearest(BeautifyRadius, Output.BeautifyStyle.RadiusChoices),
            BeautifyShadow) { Bar = BeautifyStyle.Bar, LightBar = BeautifyLightBar };
    }
}
