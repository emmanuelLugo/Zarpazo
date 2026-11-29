using System.Runtime.InteropServices;

namespace Zarpazo.Recording;

/// <summary>The video coming up from black at its start and going down to black at its end, the sound along with the picture.</summary>
internal readonly record struct VideoFades(bool In = false, bool Out = false)
{
    public const double Seconds = 0.5;

    public bool IsNone => !In && !Out;

    /// <summary>How much of the picture and the sound shows at <paramref name="time"/> of a video that ends at <paramref name="end"/>: 0 to 1.</summary>
    public double At(double time, double end)
    {
        double level = 1;
        if (In)
        {
            level = Math.Min(level, time / Seconds);
        }
        if (Out)
        {
            level = Math.Min(level, (end - time) / Seconds);
        }
        return Math.Clamp(level, 0, 1);
    }

    /// <summary>Takes a picture towards black, in place; 1 leaves it as it is.</summary>
    public static void Darken(byte[] bgra, double level)
    {
        int share = (int)Math.Round(Math.Clamp(level, 0, 1) * 256);
        if (share >= 256)
        {
            return;
        }
        for (int i = 0; i < bgra.Length; i++)
        {
            bgra[i] = (byte)(bgra[i] * share >> 8);
        }
    }

    /// <param name="pcm">16-bit stereo sound at 48 kHz that starts at <paramref name="time"/>; it is left as it is.</param>
    /// <returns>The sound faded where it falls on a fade; the same array when it falls on none.</returns>
    public byte[] Apply(byte[] pcm, double time, double end)
    {
        double length = pcm.Length / (double)(Mp4Writer.AudioChannels * 2 * Mp4Writer.AudioSampleRate);
        if (At(time, end) >= 1 && At(time + length, end) >= 1)
        {
            return pcm;
        }

        byte[] faded = (byte[])pcm.Clone();
        Span<short> samples = MemoryMarshal.Cast<byte, short>(faded.AsSpan());
        for (int i = 0; i < samples.Length; i++)
        {
            double at = time + i / Mp4Writer.AudioChannels / (double)Mp4Writer.AudioSampleRate;
            samples[i] = (short)(samples[i] * At(at, end));
        }
        return faded;
    }
}
