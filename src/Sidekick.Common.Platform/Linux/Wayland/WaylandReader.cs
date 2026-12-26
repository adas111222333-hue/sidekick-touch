using System.Runtime.InteropServices;
using System.Text;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Reads the values of a Wayland event one after the other.
/// </summary>
internal ref struct WaylandReader(ReadOnlySpan<byte> data)
{
    private ReadOnlySpan<byte> rest = data;

    /// <summary>
    /// Reads a whole number.
    /// </summary>
    public int ReadInt()
    {
        var value = MemoryMarshal.Read<int>(rest);
        rest = rest[sizeof(int)..];
        return value;
    }

    /// <summary>
    /// Reads a positive whole number, or the id of an object.
    /// </summary>
    public uint ReadUInt() => (uint)ReadInt();

    /// <summary>
    /// Reads a number with a fraction, which Wayland sends in steps of 1/256.
    /// </summary>
    public double ReadFixed() => ReadInt() / 256d;

    /// <summary>
    /// Reads a text. It is sent with its length and an ending zero, and padded to 4 bytes.
    /// </summary>
    public string ReadString()
    {
        var length = ReadInt();
        var text = length > 0 ? Encoding.UTF8.GetString(rest[..(length - 1)]) : string.Empty;
        rest = rest[((length + 3) & ~3)..];
        return text;
    }
}
