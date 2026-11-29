using System.Runtime.InteropServices;

namespace Zarpazo.Recording;

/// <summary>
/// Makes a piece of the sound louder or quieter. What would go past the top is held back for a moment (see
/// <see cref="PeakLimiter"/>) instead of coming out as crackle.
/// </summary>
internal sealed class VolumeChange(double gain)
{
    private readonly PeakLimiter _limiter = new();

    /// <param name="pcm">16-bit stereo sound; it is left as it is.</param>
    /// <returns>The sound at the new volume; the same array when there is nothing to change.</returns>
    public byte[] Apply(byte[] pcm)
    {
        if (gain == 1)
        {
            return pcm;
        }

        ReadOnlySpan<short> samples = MemoryMarshal.Cast<byte, short>(pcm);
        var louder = new float[samples.Length];
        for (int i = 0; i < samples.Length; i++)
        {
            louder[i] = (float)(samples[i] / 32768.0 * gain);
        }
        _limiter.Process(louder, 0, louder.Length);

        var result = new byte[pcm.Length];
        Span<short> written = MemoryMarshal.Cast<byte, short>(result.AsSpan());
        for (int i = 0; i < louder.Length; i++)
        {
            written[i] = (short)Math.Clamp(louder[i] * 32768, short.MinValue, short.MaxValue);
        }
        return result;
    }
}
