using System.Runtime.Versioning;
using System.Security;

namespace Sidekick.Common.Platform.Linux.WebKit;

/// <summary>
/// Makes Sidekick and the browser in it draw emoji with a font of their own.
/// <para>
/// The bundled WebKitGTK crashes on many emoji of the font that Fedora and Bazzite use (Noto Color Emoji in the COLRv1 format): 430 of its
/// 1449 emoji end the process of the page while it draws them, like the skull in the name of a build. The page then just stops, and does it
/// again each time it is opened. The own font has a simpler format that works.
/// </para>
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class EmojiFont
{
    /// <summary>
    /// Tells fontconfig, which looks up the fonts for the browser and for Avalonia, to read another file than the one of the system.
    /// </summary>
    public const string Variable = "FONTCONFIG_FILE";

    private const string SystemFile = "/etc/fonts/fonts.conf";

    private const string FolderName = "EmojiFont";

    private const string ConfigurationName = "fonts.conf";

    /// <summary>
    /// The fonts of the system without the colored ones, and the own font. It is accepted by its name, since a path doesn't save a font from a
    /// rejected pattern.
    /// </summary>
    private const string Configuration = """
        <?xml version="1.0"?>
        <!DOCTYPE fontconfig SYSTEM "urn:fontconfig:fonts.dtd">
        <fontconfig>
          <include ignore_missing="yes">{system}</include>
          <dir>{fonts}</dir>
          <selectfont>
            <acceptfont><pattern><patelt name="family"><string>Twemoji Mozilla</string></patelt></pattern></acceptfont>
            <rejectfont><pattern><patelt name="color"><bool>true</bool></patelt></pattern></rejectfont>
          </selectfont>
        </fontconfig>
        """;

    /// <summary>
    /// Sets it up. Must run before anything uses a font, and before the first process of the browser starts.
    /// </summary>
    public static void Use()
    {
        var fonts = Path.Combine(AppContext.BaseDirectory, FolderName);
        if (!Directory.Exists(fonts))
        {
            return;
        }

        try
        {
            // The AppImage is at another place after each start, so the file is written each time.
            var file = SidekickPaths.GetDataFilePath(ConfigurationName);
            var system = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } custom && custom != file ? custom : SystemFile;
            File.WriteAllText(file, Configuration.Replace("{system}", SecurityElement.Escape(system)).Replace("{fonts}", SecurityElement.Escape(fonts.TrimEnd('/'))));
            X11.Libc.setenv(Variable, file, 1);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Without it, everything except some emoji works.
        }
    }
}
