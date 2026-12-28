using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using Sidekick.Common.Platform.Linux.Wayland;

namespace Sidekick.Common.Platform.Linux.Touch;

/// <summary>
/// Catches the touches on the floating windows before X11 sees them. A game under Proton locks the mouse to itself, and X11
/// then hands it every touch, also those on windows above it: the touch button does nothing, and the game picks up or drops
/// an item instead. An invisible Wayland surface over each floating window gets the touches directly from the desktop, which
/// doesn't know about that lock.
/// </summary>
/// <remarks>
/// The surfaces use the layer shell, which KDE has and GNOME doesn't. Without it, the windows get their touches from X11.
/// </remarks>
[SupportedOSPlatform(PlatformNames.Linux)]
internal sealed class WaylandTouchCatcher(ILogger logger) : IDisposable
{
    /// <summary>
    /// The mouse counts as one more finger.
    /// </summary>
    private const int MouseId = -1;

    private const uint LeftButton = 0x110;

    private const uint OverlayLayer = 3;

    private const uint TopLeft = 1 | 4;

    private readonly Lock sync = new();

    private readonly Dictionary<nint, Surface> surfaces = [];

    private readonly Dictionary<int, Finger> fingers = [];

    private readonly List<WaylandOutput> outputs = [];

    /// <summary>
    /// The objects the desktop offers, by the name of their type.
    /// </summary>
    private readonly Dictionary<string, uint> globals = [];

    private WaylandConnection? connection;

    private TouchArea desktop;

    private volatile bool isReady;

    private uint registry;

    private uint touch;

    private uint pointer;

    private uint cursor;

    private Surface? hovered;

    private (double X, double Y) mouse;

    private bool isMousePressed;

    /// <summary>
    /// Raised on a background thread when a finger lands on, moves on or leaves one of the areas. Handlers must not wait for
    /// another thread, since the connection is locked meanwhile.
    /// </summary>
    public event Action<TouchContact>? Touched;

    /// <summary>
    /// Raised on a background thread when the mouse wheel turns above one of the areas: where, and how many steps.
    /// </summary>
    public event Action<double, double, double>? Scrolled;

    /// <summary>
    /// Raised on a background thread when touches start or stop being caught.
    /// </summary>
    public event Action? ReadyChanged;

    /// <summary>
    /// Gets a value indicating whether touches are caught. The windows below must not get in the way then, since the
    /// desktop puts them above the surfaces that catch the touches.
    /// </summary>
    public bool IsReady => isReady;

    /// <summary>
    /// Connects to the desktop.
    /// </summary>
    /// <param name="display">The Wayland display, like "wayland-0".</param>
    public void Start(string display)
    {
        lock (sync)
        {
            connection = WaylandConnection.Connect(display, sync);
            registry = connection.Create(OnRegistry);
            connection.Request(WaylandConnection.Display, 1, registry);

            // Answered after the desktop has listed everything it can do.
            connection.Request(WaylandConnection.Display, 0, connection.Create(OnListed));
            connection.Flush();
        }

        new Thread(Run)
        {
            IsBackground = true,
            Name = "Sidekick Touch",
        }.Start(connection);
    }

    private void Run(object? state)
    {
        try
        {
            ((WaylandConnection)state!).Run();
        }
        catch (Exception e)
        {
            lock (sync)
            {
                if (connection == null)
                {
                    return;
                }

                connection.Dispose();
                connection = null;
                isReady = false;
            }

            logger.LogWarning(e, "[Touch] Lost the direct line to the touchscreen, touches come through X11 now.");
            ReadyChanged?.Invoke();
        }
    }

    /// <summary>
    /// Catches the touches on an area.
    /// </summary>
    /// <param name="window">The window the area belongs to. It has one area at a time.</param>
    /// <param name="area">The area in screen pixels, or null to stop.</param>
    /// <param name="allScreens">All screens together, in the same pixels.</param>
    public void Catch(nint window, TouchArea? area, TouchArea allScreens)
    {
        lock (sync)
        {
            try
            {
                if (area is not { } place)
                {
                    if (surfaces.Remove(window, out var removed))
                    {
                        Unmap(removed);
                    }
                }
                else
                {
                    desktop = allScreens;
                    if (!surfaces.TryGetValue(window, out var surface))
                    {
                        surfaces[window] = surface = new Surface();
                    }

                    surface.Pixels = place;
                    Map(surface);
                }

                connection?.Flush();
            }
            catch (Exception e)
            {
                // The thread that reads notices a lost connection, too, and cleans up.
                logger.LogWarning(e, "[Touch] Could not catch the touches on a window.");
            }
        }
    }

    /// <summary>
    /// Lets the mouse through one spot of an area.
    /// </summary>
    /// <param name="window">The window the area belongs to.</param>
    /// <param name="hole">The spot in screen pixels, or null to close it.</param>
    public void OpenHole(nint window, TouchArea? hole)
    {
        lock (sync)
        {
            if (!surfaces.TryGetValue(window, out var surface) || surface.Hole == hole)
            {
                return;
            }

            surface.Hole = hole;
            if (connection is not { } wayland || surface.Id == 0)
            {
                return;
            }

            try
            {
                CutHole(wayland, surface);
                wayland.Request(surface.Id, 6);
                wayland.Flush();
            }
            catch (Exception e)
            {
                logger.LogWarning(e, "[Touch] Could not let the mouse through to the game.");
            }
        }
    }

    #region What the desktop can do

    private void OnRegistry(int code, ref WaylandReader reader)
    {
        var name = reader.ReadUInt();
        if (code == 1)
        {
            if (outputs.RemoveAll(output => output.Name == name) > 0)
            {
                MapAll();
            }

            return;
        }

        var type = reader.ReadString();
        var version = reader.ReadUInt();
        switch (type)
        {
            case "wl_compositor": Bind(4); break;
            case "wl_seat": Bind(5, OnSeat); break;
            case "zwlr_layer_shell_v1": Bind(1); break;
            case "wp_viewporter": Bind(1); break;
            case "wp_single_pixel_buffer_manager_v1": Bind(1); break;
            case "wp_cursor_shape_manager_v1": Bind(1); break;
            case "zxdg_output_manager_v1": Bind(2); DescribeOutputs(); break;
            case "wl_output":
                outputs.Add(new WaylandOutput { Name = name, Id = Bind(2, isShared: false) });
                DescribeOutputs();
                break;
        }

        uint Bind(uint supported, WaylandEventHandler? handler = null, bool isShared = true)
        {
            var id = connection!.Create(handler);
            connection.Request(registry, 0, name, type, Math.Min(version, supported), id);
            if (isShared)
            {
                globals.TryAdd(type, id);
            }

            return id;
        }
    }

    private void OnListed(int code, ref WaylandReader reader)
    {
        string[] needed = ["wl_compositor", "wl_seat", "zwlr_layer_shell_v1", "wp_viewporter", "wp_single_pixel_buffer_manager_v1", "zxdg_output_manager_v1"];
        var missing = needed.Where(type => !globals.ContainsKey(type)).ToList();
        if (missing.Count > 0)
        {
            logger.LogInformation("[Touch] The desktop has no {Missing}, touches come through X11.", string.Join(", ", missing));
            return;
        }

        isReady = true;
        logger.LogInformation("[Touch] Touches come directly from the desktop.");
        MapAll();
        ReadyChanged?.Invoke();
    }

    private void DescribeOutputs()
    {
        if (!globals.TryGetValue("zxdg_output_manager_v1", out var manager))
        {
            return;
        }

        foreach (var output in outputs.Where(output => !output.IsDescribed))
        {
            output.IsDescribed = true;
            connection!.Request(manager, 1, connection.Create((int code, ref WaylandReader reader) =>
            {
                switch (code)
                {
                    case 0:
                        output.Area = output.Area with { X = reader.ReadInt(), Y = reader.ReadInt() };
                        break;
                    case 1:
                        output.Area = output.Area with { Width = reader.ReadInt(), Height = reader.ReadInt() };
                        MapAll();
                        break;
                }
            }), output.Id);
        }
    }

    #endregion

    #region Surfaces

    private void MapAll()
    {
        foreach (var surface in surfaces.Values)
        {
            Map(surface);
        }
    }

    private WaylandTouchMap GetMap() => new(desktop, WaylandTouchMap.Join([.. outputs.Select(output => output.Area).Where(area => !area.IsEmpty)]));

    private void Map(Surface surface)
    {
        var map = GetMap();
        if (!isReady || connection is not { } wayland || !map.IsUsable || surface.Pixels.IsEmpty)
        {
            return;
        }

        var units = map.ToUnits(surface.Pixels);
        var output = outputs.FirstOrDefault(output => output.Area.Contains(units.X + units.Width / 2, units.Y + units.Height / 2)) ?? outputs[0];
        if (surface.Id != 0 && surface.OutputId != output.Id)
        {
            // A surface stays on the screen it was made for.
            Unmap(surface);
        }
        else if (surface.Id != 0 && surface.Units == units)
        {
            return;
        }

        surface.Units = units;
        if (surface.Id == 0)
        {
            surface.OutputId = output.Id;
            surface.Id = wayland.Create();
            wayland.Request(globals["wl_compositor"], 0, surface.Id);
            surface.LayerId = wayland.Create((int code, ref WaylandReader reader) => OnLayer(surface, code, ref reader));
            wayland.Request(globals["zwlr_layer_shell_v1"], 0, surface.LayerId, surface.Id, output.Id, OverlayLayer, "sidekick-touch");
            surface.ViewportId = wayland.Create();
            wayland.Request(globals["wp_viewporter"], 1, surface.ViewportId, surface.Id);

            // From the corner of the screen, also where the taskbar is, and never with the focus.
            wayland.Request(surface.LayerId, 1, TopLeft);
            wayland.Request(surface.LayerId, 2, -1);
            wayland.Request(surface.LayerId, 4, 0);
        }

        if (surface.Hole != null)
        {
            CutHole(wayland, surface);
        }

        wayland.Request(surface.LayerId, 0, units.Width, units.Height);
        wayland.Request(surface.LayerId, 3, units.Y - output.Area.Y, 0, 0, units.X - output.Area.X);
        if (surface.IsMapped)
        {
            wayland.Request(surface.ViewportId, 2, units.Width, units.Height);
        }

        wayland.Request(surface.Id, 6);
    }

    /// <summary>
    /// The desktop gives all fingers to the area the first one landed on. As soon as the last one is lifted, the next one could land in a
    /// hole, and would be a click in the game.
    /// </summary>
    private void CloseHoles()
    {
        foreach (var surface in surfaces.Values.Where(surface => surface.Hole != null))
        {
            surface.Hole = null;
            if (surface.Id != 0)
            {
                CutHole(connection!, surface);
                connection!.Request(surface.Id, 6);
            }
        }

        connection!.Flush();
    }

    /// <summary>
    /// Tells the desktop which part of a surface gets the mouse and new touches. Applied with the next commit.
    /// </summary>
    private void CutHole(WaylandConnection wayland, Surface surface)
    {
        const uint everything = 0;
        if (surface.Hole is not { } pixels)
        {
            wayland.Request(surface.Id, 5, everything);
            return;
        }

        var hole = GetMap().ToUnits(pixels);
        var region = wayland.Create();
        wayland.Request(globals["wl_compositor"], 1, region);
        wayland.Request(region, 1, 0, 0, surface.Units.Width, surface.Units.Height);
        wayland.Request(region, 2, hole.X - surface.Units.X, hole.Y - surface.Units.Y, hole.Width, hole.Height);
        wayland.Request(surface.Id, 5, region);
        wayland.Request(region, 0);
    }

    private void OnLayer(Surface surface, int code, ref WaylandReader reader)
    {
        if (code == 1)
        {
            Unmap(surface);
            return;
        }

        var wayland = connection!;
        wayland.Request(surface.LayerId, 6, reader.ReadUInt());
        if (!surface.IsMapped)
        {
            // One fully transparent pixel, stretched over the area. The surface keeps it after it is destroyed.
            surface.IsMapped = true;
            var pixel = wayland.Create();
            wayland.Request(globals["wp_single_pixel_buffer_manager_v1"], 1, pixel, 0u, 0u, 0u, 0u);
            wayland.Request(surface.Id, 1, pixel, 0, 0);
            wayland.Request(surface.ViewportId, 2, surface.Units.Width, surface.Units.Height);
            wayland.Request(surface.Id, 2, 0, 0, surface.Units.Width, surface.Units.Height);
            wayland.Request(surface.Id, 6);
            wayland.Request(pixel, 0);
            return;
        }

        wayland.Request(surface.Id, 6);
    }

    private void Unmap(Surface surface)
    {
        if (surface.Id == 0)
        {
            return;
        }

        if (connection is { } wayland)
        {
            wayland.Request(surface.ViewportId, 0);
            wayland.Request(surface.LayerId, 7);
            wayland.Request(surface.Id, 0);
            wayland.Forget(surface.LayerId);
        }

        surface.Id = 0;
        surface.IsMapped = false;
        foreach (var id in fingers.Where(finger => finger.Value.Surface == surface).Select(finger => finger.Key).ToList())
        {
            // The rest of this touch never comes, and whoever got the first part must not wait for it.
            fingers.Remove(id, out var finger);
            Raise(TouchPhase.Cancel, id, finger!);
        }

        if (hovered == surface)
        {
            hovered = null;
            isMousePressed = false;
        }
    }

    #endregion

    #region Fingers and mouse

    private void OnSeat(int code, ref WaylandReader reader)
    {
        if (code != 0)
        {
            return;
        }

        var seat = globals["wl_seat"];
        var devices = reader.ReadUInt();
        if ((devices & 1) == 0 && cursor != 0)
        {
            connection!.Request(cursor, 0);
            cursor = 0;
        }

        Update(ref pointer, (devices & 1) != 0, 0, 1, OnPointer);
        Update(ref touch, (devices & 4) != 0, 2, 0, OnTouch);

        void Update(ref uint device, bool isThere, int getCode, int releaseCode, WaylandEventHandler handler)
        {
            if (isThere == (device != 0))
            {
                return;
            }

            if (isThere)
            {
                device = connection!.Create(handler);
                connection.Request(seat, getCode, device);
                return;
            }

            connection!.Request(device, releaseCode);
            connection.Forget(device);
            device = 0;
        }
    }

    private void OnTouch(int code, ref WaylandReader reader)
    {
        switch (code)
        {
            case 0:
                reader.ReadUInt();
                reader.ReadUInt();
                var surface = surfaces.Values.FirstOrDefault(Is(reader.ReadUInt()));
                var id = reader.ReadInt();
                if (surface != null)
                {
                    fingers[id] = new Finger(surface, reader.ReadFixed(), reader.ReadFixed());
                    Raise(TouchPhase.Down, id, fingers[id]);
                }

                break;
            case 1:
                reader.ReadUInt();
                reader.ReadUInt();
                id = reader.ReadInt();
                if (fingers.Remove(id, out var lifted))
                {
                    // The desktop doesn't tell where, so it is the last known place.
                    Raise(TouchPhase.Up, id, lifted);
                }

                if (fingers.Count == 0)
                {
                    CloseHoles();
                }

                break;
            case 2:
                reader.ReadUInt();
                id = reader.ReadInt();
                if (fingers.TryGetValue(id, out var moved))
                {
                    fingers[id] = moved with { X = reader.ReadFixed(), Y = reader.ReadFixed() };
                    Raise(TouchPhase.Move, id, fingers[id]);
                }

                break;
            case 4:
                foreach (var (finger, place) in fingers)
                {
                    Raise(TouchPhase.Cancel, finger, place);
                }

                fingers.Clear();
                CloseHoles();
                break;
        }
    }

    private void OnPointer(int code, ref WaylandReader reader)
    {
        switch (code)
        {
            case 0:
                var serial = reader.ReadUInt();
                hovered = surfaces.Values.FirstOrDefault(Is(reader.ReadUInt()));
                mouse = (reader.ReadFixed(), reader.ReadFixed());
                ShowCursor(serial);
                break;
            case 1:
                hovered = null;
                break;
            case 2:
                reader.ReadUInt();
                mouse = (reader.ReadFixed(), reader.ReadFixed());
                if (isMousePressed && hovered != null)
                {
                    Raise(TouchPhase.Move, MouseId, new Finger(hovered, mouse.X, mouse.Y));
                }

                break;
            case 3:
                reader.ReadUInt();
                reader.ReadUInt();
                var isLeft = reader.ReadUInt() == LeftButton;
                var isPressed = reader.ReadUInt() == 1;
                if (isLeft && hovered != null && isPressed != isMousePressed)
                {
                    isMousePressed = isPressed;
                    Raise(isPressed ? TouchPhase.Down : TouchPhase.Up, MouseId, new Finger(hovered, mouse.X, mouse.Y));
                }

                break;
            case 4:
                const double UnitsPerStep = 15;
                reader.ReadUInt();
                var isVertical = reader.ReadUInt() == 0;
                if (isVertical && hovered != null)
                {
                    var place = GetMap().ToPixels(hovered.Units.X + mouse.X, hovered.Units.Y + mouse.Y);
                    Scrolled?.Invoke(place.X, place.Y, reader.ReadFixed() / UnitsPerStep);
                }

                break;
        }
    }

    /// <summary>
    /// A surface without a cursor would keep whatever the last window showed.
    /// </summary>
    private void ShowCursor(uint serial)
    {
        if (!globals.TryGetValue("wp_cursor_shape_manager_v1", out var manager))
        {
            return;
        }

        if (cursor == 0)
        {
            cursor = connection!.Create();
            connection.Request(manager, 1, cursor, pointer);
        }

        const uint arrow = 1;
        connection!.Request(cursor, 1, serial, arrow);
    }

    private static Func<Surface, bool> Is(uint id) => surface => surface.Id == id;

    private void Raise(TouchPhase phase, int id, Finger finger)
    {
        var units = finger.Surface.Units;
        var pixels = GetMap().ToPixels(units.X + finger.X, units.Y + finger.Y);
        Touched?.Invoke(new TouchContact(phase, id, pixels.X, pixels.Y));
    }

    #endregion

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (sync)
        {
            isReady = false;
            connection?.Dispose();
            connection = null;
        }
    }

    /// <summary>
    /// The invisible surface over a window.
    /// </summary>
    private sealed class Surface
    {
        public TouchArea Pixels { get; set; }

        public TouchArea Units { get; set; }

        public TouchArea? Hole { get; set; }

        public uint OutputId { get; set; }

        public uint Id { get; set; }

        public uint LayerId { get; set; }

        public uint ViewportId { get; set; }

        public bool IsMapped { get; set; }
    }

    /// <summary>
    /// The last place of a finger on a surface.
    /// </summary>
    private sealed record Finger(Surface Surface, double X, double Y);
}
