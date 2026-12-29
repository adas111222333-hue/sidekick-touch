using System.Buffers.Binary;
using Sidekick.Common.Platform.Sounds;
using Xunit;

namespace Sidekick.Common.Platform.Tests;

public class WaveVolumeTests
{
    private const int Header = 44;

    [Theory]
    [InlineData(100, 10000)]
    [InlineData(50, 2500)]
    [InlineData(0, 0)]
    [InlineData(150, 10000)]
    public void ChangesOnlyTheSamples(int percent, int expected)
    {
        var wave = new byte[Header + 4];
        Array.Fill(wave, (byte)7, 0, Header);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(Header), 10000);
        BinaryPrimitives.WriteInt16LittleEndian(wave.AsSpan(Header + 2), -10000);

        var result = WaveVolume.Change(wave, percent);

        Assert.Equal(wave.Take(Header), result.Take(Header));
        Assert.Equal(expected, BinaryPrimitives.ReadInt16LittleEndian(result.AsSpan(Header)));
        Assert.Equal(-expected, BinaryPrimitives.ReadInt16LittleEndian(result.AsSpan(Header + 2)));
    }

    [Theory]
    [InlineData("money")]
    [InlineData("soft")]
    public void ShipsTheSounds(string name)
    {
        using var stream = typeof(WaveVolume).Assembly.GetManifestResourceStream($"Sidekick.Sounds.{name}.wav");

        Assert.NotNull(stream);
        Assert.True(stream!.Length > Header);
    }
}
