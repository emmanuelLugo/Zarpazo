using System.Runtime.InteropServices;

namespace Zarpazo.Recording;

/// <summary>How loud a recording is moment by moment, one level every 20 ms: what the waveform on the timeline shows.</summary>
internal sealed class SoundLevels
{
    public const double BlockSeconds = 0.02;
    private const int BlockFrames = (int)(Mp4Writer.AudioSampleRate * BlockSeconds);

    private readonly float[] _levels; // the root mean square of each block, 0 to 1

    public SoundLevels(float[] levels)
    {
        _levels = levels;
        // What the waveform is drawn against: nearly the loudest, so one bang does not flatten everything else.
        Loud = Percentile(0.99);
    }

    /// <summary>The level of the loud parts of the recording; 0 for one with no sound at all.</summary>
    public float Loud { get; }

    /// <summary>The levels of a video file's sound; null when it has none. Takes a moment for a long recording.</summary>
    /// <exception cref="OperationCanceledException">Stopped through <paramref name="stop"/>.</exception>
    public static SoundLevels? Read(string path, CancellationToken stop = default)
    {
        var squares = new List<double>();
        try
        {
            using var reader = new AudioChunkReader(path);
            while (reader.Read(out TimeSpan time) is { } pcm)
            {
                stop.ThrowIfCancellationRequested();
                ReadOnlySpan<short> samples = MemoryMarshal.Cast<byte, short>(pcm);
                long first = (long)Math.Round(time.TotalSeconds * Mp4Writer.AudioSampleRate);
                for (int i = 0; i + 1 < samples.Length; i += Mp4Writer.AudioChannels)
                {
                    long frame = first + i / Mp4Writer.AudioChannels;
                    if (frame < 0)
                    {
                        continue;
                    }
                    int block = (int)(frame / BlockFrames);
                    while (squares.Count <= block)
                    {
                        squares.Add(0);
                    }
                    double left = samples[i] / 32768.0, right = samples[i + 1] / 32768.0;
                    squares[block] += (left * left + right * right) / 2;
                }
            }
        }
        catch (COMException)
        {
            return null; // no sound track
        }
        return squares.Count == 0 ? null : new SoundLevels([.. squares.Select(sum => (float)Math.Sqrt(sum / BlockFrames))]);
    }

    /// <summary>The loudest level between two moments of the recording, in seconds.</summary>
    public float Loudest(double from, double to)
    {
        int first = Math.Clamp((int)(from / BlockSeconds), 0, _levels.Length);
        int end = Math.Clamp((int)Math.Ceiling(to / BlockSeconds), first, _levels.Length);
        float loudest = 0;
        for (int i = first; i < end; i++)
        {
            loudest = Math.Max(loudest, _levels[i]);
        }
        return loudest;
    }

    // The level that this share of the blocks stays under.
    private float Percentile(double share)
    {
        if (_levels.Length == 0)
        {
            return 0;
        }
        float[] sorted = (float[])_levels.Clone();
        Array.Sort(sorted);
        return sorted[(int)(share * (sorted.Length - 1))];
    }
}
