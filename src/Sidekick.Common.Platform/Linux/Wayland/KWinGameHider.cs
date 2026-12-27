using System.Runtime.Versioning;
using System.Text.Json;

namespace Sidekick.Common.Platform.Linux.Wayland;

/// <summary>
/// Puts the game away on KDE and brings it back. Some games refuse to be minimized. Showing the desktop instead ends as soon as any
/// window opens, like an on-screen keyboard, and then the game is back. So such a game goes to a virtual desktop of its own.
/// </summary>
[SupportedOSPlatform(PlatformNames.Linux)]
internal static class KWinGameHider
{
    private const string ScriptName = "sidekick-game";

    /// <summary>
    /// The name of the virtual desktop. It only exists while the game is away.
    /// </summary>
    private const string DesktopName = "Game (Sidekick)";

    private const string HideScript = """
        var game = workspace.activeWindow;
        if (game && String(game.resourceClass).toLowerCase() === {class}) {
            game.minimized = true;
            if (!game.minimized) {
                var home = workspace.currentDesktop;
                var find = function () { return workspace.desktops.find(function (x) { return x.name === {desktop}; }); };
                if (!find()) workspace.createDesktop(workspace.desktops.length, {desktop});
                if (find()) {
                    game.desktops = [find()];
                    workspace.currentDesktop = home;

                    // It would keep the focus, and get everything that is typed.
                    workspace.activeWindow = null;
                }
            }
        }
        """;

    private const string ReturnScript = """
        var focused = workspace.activeWindow;
        var away = workspace.desktops.find(function (x) { return x.name === {desktop}; });
        var home = workspace.desktops.find(function (x) { return x.name !== {desktop}; });
        if (away && home) {
            workspace.stackingOrder.forEach(function (x) {
                if (x.desktops.length === 1 && x.desktops[0].name === {desktop}) x.desktops = [workspace.currentDesktop.name === {desktop} ? home : workspace.currentDesktop];
            });
            if (workspace.currentDesktop.name === {desktop}) workspace.currentDesktop = home;
            workspace.removeDesktop(away);

            // Moving windows around can take the focus away from the game that just came back.
            if (focused) workspace.activeWindow = focused;
        }
        var games = workspace.stackingOrder.filter(function (x) { return {class} !== "" && String(x.resourceClass).toLowerCase() === {class}; });
        if (games.length > 0) {
            games[games.length - 1].minimized = false;
            workspace.activeWindow = games[games.length - 1];
        }
        """;

    /// <summary>
    /// Puts the game away. It has to have the focus.
    /// </summary>
    /// <param name="windowClass">The class of its window.</param>
    public static Task HideAsync(string windowClass) => KWinScript.RunAsync(ScriptName, Fill(HideScript, windowClass));

    /// <summary>
    /// Brings the game back and removes its desktop.
    /// </summary>
    /// <param name="windowClass">The class of its window, or an empty text to only put things in order again.</param>
    public static Task ReturnAsync(string windowClass) => KWinScript.RunAsync(ScriptName, Fill(ReturnScript, windowClass));

    private static string Fill(string script, string windowClass) => script.Replace("{class}", JsonSerializer.Serialize(windowClass.ToLowerInvariant())).Replace("{desktop}", JsonSerializer.Serialize(DesktopName));
}
