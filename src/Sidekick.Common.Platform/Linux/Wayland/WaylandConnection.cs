using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Handles an event of a Wayland object.
/// </summary>
/// <param name="code">The number of the event in its protocol.</param>
/// <param name="reader">The values of the event.</param>
internal delegate void WaylandEventHandler(int code, ref WaylandReader reader);

/// <summary>
/// A small connection to the Wayland desktop, next to the X11 one Avalonia uses. It speaks the wire protocol itself, since
/// only a handful of requests are needed: https://wayland.freedesktop.org/docs/html/ch04.html#sect-Protocol-Wire-Format.
/// </summary>
/// <remarks>
/// Every call has to be made while holding <paramref name="sync"/>. Events are handled while it is held, too.
/// </remarks>
internal sealed class WaylandConnection(Socket socket, Lock sync) : IDisposable
{
    /// <summary>
    /// The object every connection starts with.
    /// </summary>
    public const uint Display = 1;

    private const int HeaderSize = 8;

    private readonly Dictionary<uint, WaylandEventHandler> handlers = [];

    private readonly Queue<uint> freeIds = [];

    private readonly List<byte> pending = [];

    private uint lastId = Display;

    /// <summary>
    /// Connects to a Wayland display.
    /// </summary>
    /// <param name="display">The display, like "wayland-0", or the path of its socket.</param>
    /// <param name="sync">Guards the connection.</param>
    public static WaylandConnection Connect(string display, Lock sync)
    {
        var path = Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? "/", display);
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Connect(new UnixDomainSocketEndPoint(path));
            return new WaylandConnection(socket, sync);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Gets an id for a new object. The next request must be the one that creates it.
    /// </summary>
    /// <param name="handler">Handles the events of the object, or null to ignore them.</param>
    public uint Create(WaylandEventHandler? handler = null)
    {
        if (!freeIds.TryDequeue(out var id))
        {
            id = ++lastId;
        }

        if (handler != null)
        {
            handlers[id] = handler;
        }

        return id;
    }

    /// <summary>
    /// Stops handling the events of an object, after the request that destroys it.
    /// </summary>
    public void Forget(uint id) => handlers.Remove(id);

    /// <summary>
    /// Queues a request until <see cref="Flush"/>.
    /// </summary>
    /// <param name="id">The object.</param>
    /// <param name="code">The number of the request in its protocol.</param>
    /// <param name="values">Its values: int, uint or string.</param>
    public void Request(uint id, int code, params ReadOnlySpan<object> values)
    {
        var start = pending.Count;
        Write((int)id);
        Write(0);
        foreach (var value in values)
        {
            switch (value)
            {
                case int number: Write(number); break;
                case uint number: Write((int)number); break;
                case string text: Write(text); break;
                default: throw new ArgumentException($"Can't send a {value.GetType().Name}.", nameof(values));
            }
        }

        var size = pending.Count - start;
        MemoryMarshal.Write(CollectionsMarshal.AsSpan(pending)[(start + sizeof(int))..], (size << 16) | code);
    }

    /// <summary>
    /// Sends the queued requests.
    /// </summary>
    public void Flush()
    {
        var data = CollectionsMarshal.AsSpan(pending);
        while (data.Length > 0)
        {
            data = data[socket.Send(data)..];
        }

        pending.Clear();
    }

    /// <summary>
    /// Handles events until the connection is closed. Always ends with an exception.
    /// </summary>
    public void Run()
    {
        // An event has at most 64 KB, since its size has 16 bits.
        var buffer = new byte[1 << 17];
        var length = 0;
        while (true)
        {
            var received = socket.Receive(buffer.AsSpan(length));
            if (received == 0)
            {
                throw new IOException("The desktop closed the connection.");
            }

            length += received;
            var offset = 0;
            lock (sync)
            {
                while (length - offset >= HeaderSize)
                {
                    var message = buffer.AsSpan(offset, length - offset);
                    var id = MemoryMarshal.Read<uint>(message);
                    var header = MemoryMarshal.Read<uint>(message[sizeof(uint)..]);
                    var size = (int)(header >> 16);
                    if (message.Length < size)
                    {
                        break;
                    }

                    var reader = new WaylandReader(message[HeaderSize..size]);
                    Handle(id, (int)(header & 0xFFFF), ref reader);
                    offset += size;
                }

                Flush();
            }

            buffer.AsSpan(offset, length - offset).CopyTo(buffer);
            length -= offset;
        }
    }

    private void Handle(uint id, int code, ref WaylandReader reader)
    {
        if (id != Display)
        {
            handlers.GetValueOrDefault(id)?.Invoke(code, ref reader);
            return;
        }

        switch (code)
        {
            case 0:
                var failed = reader.ReadUInt();
                var error = reader.ReadUInt();
                throw new IOException($"The desktop refused a request of object {failed} with error {error}: {reader.ReadString()}");
            case 1:
                freeIds.Enqueue(reader.ReadUInt());
                break;
        }
    }

    private void Write(int value)
    {
        Span<byte> data = stackalloc byte[sizeof(int)];
        MemoryMarshal.Write(data, value);
        pending.AddRange(data);
    }

    private void Write(string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        Write(data.Length + 1);
        pending.AddRange(data);
        pending.AddRange(new byte[((data.Length + 4) & ~3) - data.Length]);
    }

    /// <inheritdoc/>
    public void Dispose() => socket.Dispose();
}
