using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Sidekick.Common.Platform.Linux.Libraries;

/// <summary>
/// Keeps Sidekick's own HarfBuzz apart from the one of the system. Sidekick draws its windows with the first and GTK uses the second, and both have
/// functions with the same names. The own one looks up its functions only when it needs them, and by then it can find those of the system. The two
/// versions store their data in different ways, so that ends in a crash, at any time.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class OwnHarfBuzz
{
    private const string FileName = "libHarfBuzzSharp.so";

    /// <summary>
    /// Look up all functions right away.
    /// </summary>
    private const int Now = 0x2;

    /// <summary>
    /// Look in the library itself before anywhere else.
    /// </summary>
    private const int DeepBind = 0x8;

    /// <summary>
    /// Loads it, with all its functions. .NET gets this one when it asks for it later. Must run before anything loads GTK.
    /// </summary>
    public static void Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, FileName);
        if (!File.Exists(path)) return;

        // It is never closed. When it can't be loaded, .NET tries it again and reports why.
        dlopen(path, Now | DeepBind);
    }

    [DllImport("libc")]
    private static extern nint dlopen([MarshalAs(UnmanagedType.LPUTF8Str)] string path, int flags);
}
