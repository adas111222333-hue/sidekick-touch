using System.Runtime.Versioning;
using Tmds.DBus.Protocol;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Runs a small script in the window manager of KDE, which can do more with the windows of other programs than those programs' protocols allow.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class KWinScript
{
    private const string KWinService = "org.kde.KWin";

    /// <summary>
    /// Only the user can read the runtime directory, so nobody else can change the script.
    /// </summary>
    private static string? Folder => Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");

    /// <summary>
    /// Gets a value indicating whether this is KDE.
    /// </summary>
    public static bool IsAvailable => WaylandSession.IsKde && DBusAddress.Session != null && !string.IsNullOrEmpty(Folder);

    /// <summary>
    /// Runs a script.
    /// </summary>
    /// <param name="name">The name of the script. One with the same name is replaced.</param>
    /// <param name="script">The script.</param>
    /// <param name="listening">How long the script stays to listen to what happens. Everything it does at once is done when this returns.</param>
    /// <param name="cancellationToken">Ends the listening early.</param>
    public static async Task RunAsync(string name, string script, TimeSpan listening = default, CancellationToken cancellationToken = default)
    {
        var path = Path.Combine(Folder!, $"{name}-{Environment.ProcessId}.js");
        try
        {
            await File.WriteAllTextAsync(path, script);
            using var bus = new DBusConnection(DBusAddress.Session!);
            await bus.ConnectAsync();
            await CallAsync(bus, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", name);
            var id = await LoadAsync(bus, path, name);
            if (id < 0)
            {
                throw new InvalidOperationException("KWin refused to load the script.");
            }

            await CallAsync(bus, $"/Scripting/Script{id}", "org.kde.kwin.Script", "run");
            await Task.Delay(listening, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            await CallAsync(bus, "/Scripting", "org.kde.kwin.Scripting", "unloadScript", name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static Task<int> LoadAsync(DBusConnection bus, string path, string name)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: KWinService, path: "/Scripting", @interface: "org.kde.kwin.Scripting", member: "loadScript", signature: "ss");
        writer.WriteString(path);
        writer.WriteString(name);
        return bus.CallMethodAsync(writer.CreateMessage(), (message, _) => message.GetBodyReader().ReadInt32());
    }

    private static Task CallAsync(DBusConnection bus, string path, string type, string method, string? argument = null)
    {
        using var writer = bus.GetMessageWriter();
        writer.WriteMethodCallHeader(destination: KWinService, path: path, @interface: type, member: method, signature: argument == null ? null : "s");
        if (argument != null)
        {
            writer.WriteString(argument);
        }

        return bus.CallMethodAsync(writer.CreateMessage());
    }
}
