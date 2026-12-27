using Microsoft.Extensions.DependencyInjection;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;

namespace Sidekick.Common.Ui.Touch;

/// <summary>
/// Knows whether the player uses fingers. With only a mouse, nothing floats above the game: the hotkeys do the same.
/// </summary>
/// <param name="settingsService">The settings.</param>
/// <param name="serviceProvider">Has the touch platform only on Linux.</param>
public sealed class TouchMode(ISettingsService settingsService, IServiceProvider serviceProvider)
{
    /// <summary>
    /// The buttons are there when the computer has a touchscreen.
    /// </summary>
    public const string Automatic = "auto";

    /// <summary>
    /// The buttons are always there.
    /// </summary>
    public const string On = "on";

    /// <summary>
    /// The buttons are never there.
    /// </summary>
    public const string Off = "off";

    private readonly ITouchPlatform? platform = serviceProvider.GetService<ITouchPlatform>();

    /// <summary>
    /// Gets a value indicating whether the computer has a touchscreen.
    /// </summary>
    public bool HasTouchscreen => platform is { HasTouchscreen: true };

    /// <summary>
    /// Gets what the player chose.
    /// </summary>
    public async Task<string> GetChoiceAsync() => await settingsService.GetBoolAsync(TouchSettingKeys.ButtonEnabled)
        ? await settingsService.GetStringAsync(TouchSettingKeys.Buttons) ?? Automatic
        : Off;

    /// <summary>
    /// Saves what the player chose.
    /// </summary>
    /// <param name="choice">One of the constants above.</param>
    public async Task ChooseAsync(string choice)
    {
        await settingsService.SetAsync(TouchSettingKeys.Buttons, choice);

        // Older versions only had this one, and it is off for players who didn't want the buttons back then.
        await settingsService.SetAsync(TouchSettingKeys.ButtonEnabled, true);
    }

    /// <summary>
    /// Whether the buttons are shown above the game.
    /// </summary>
    public async Task<bool> IsOnAsync() => platform != null && await GetChoiceAsync() switch
    {
        On => true,
        Off => false,
        _ => platform.HasTouchscreen,
    };
}
