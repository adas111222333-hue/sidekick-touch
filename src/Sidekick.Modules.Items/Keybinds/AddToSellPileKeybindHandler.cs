using Sidekick.Common.Notices;
using Sidekick.Common.Platform;
using Sidekick.Common.Settings;
using Sidekick.Common.Settings.Input;
using Sidekick.Modules.Items.Shop.Sell;

namespace Sidekick.Modules.Items.Keybinds;

/// <summary>
/// Puts the item under the mouse on the pile of things to sell, without opening anything. A short message says what it is about worth.
/// </summary>
/// <param name="copier">Copies the item.</param>
/// <param name="pile">Takes the item.</param>
/// <param name="processProvider">Knows whether the game is in front.</param>
/// <param name="settingsService">Has the key.</param>
/// <param name="notices">Shows the answer.</param>
public class AddToSellPileKeybindHandler(ItemCopier copier, SellPile pile, IProcessProvider processProvider, ISettingsService settingsService, NoticeBoard notices)
    : KeybindHandler(settingsService, DesktopSettingKeys.AddToSellPile)
{
    private readonly ISettingsService settingsService = settingsService;

    /// <inheritdoc/>
    protected override async Task<List<string?>> GetKeybinds() => [await settingsService.GetStringAsync(DesktopSettingKeys.AddToSellPile)];

    /// <inheritdoc/>
    public override bool IsValid(string keybind) => processProvider.IsPathOfExileInFocus;

    /// <inheritdoc/>
    public override async Task Execute(string keybind)
    {
        if (await copier.CopyAsync() is not { } text)
        {
            notices.Add(new Notice(NoticeKind.Money, "There is no item", $"Point at one and press {keybind}.") { IsAnswer = true });
            return;
        }

        var before = pile.All.Count;
        var answer = await pile.AddAsync(text);
        notices.Add(new Notice(NoticeKind.Money, pile.All.Count > before ? "On your sell pile" : "Not on your sell pile", answer, pile.Page) { IsAnswer = true });
    }
}
