using System.Buffers.Binary;

namespace Sidekick.Common.Platform.Sounds;

/// <summary>
/// Makes a sound louder or quieter. Every program that plays sounds has another way to say that, and some have none.
/// </summary>
public static class WaveVolume
{
    /// <summary>
    /// How long the start of a simple WAV file is, before its samples.
    /// </summary>
    private const int HeaderSize = 44;

    /// <summary>
    /// Changes the volume of a WAV file with 16 bits.
    /// </summary>
    /// <param name="wave">The file.</param>
    /// <param name="percent">The volume, from 0 to 100. The ear hears half of it as half as loud.</param>
    /// <returns>A new file.</returns>
    public static byte[] Change(byte[] wave, int percent)
    {
        var share = Math.Clamp(percent, 0, 100) / 100d;
        var factor = share * share;
        var result = wave.ToArray();
        for (var i = HeaderSize; i + 1 < result.Length; i += sizeof(short))
        {
            var sample = result.AsSpan(i, sizeof(short));
            BinaryPrimitives.WriteInt16LittleEndian(sample, (short)(BinaryPrimitives.ReadInt16LittleEndian(sample) * factor));
        }

        return result;
    }
}
