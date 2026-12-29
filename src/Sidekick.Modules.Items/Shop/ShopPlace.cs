using Sidekick.Modules.Items.Shop.Prices;

namespace Sidekick.Modules.Items.Shop;

/// <summary>
/// Remembers where the player was in the shop, to be there again after a look at an offer or the game.
/// </summary>
public sealed class ShopPlace
{
    /// <summary>
    /// The last page of the shop.
    /// </summary>
    public string Tab { get; set; } = "deals";

    /// <summary>
    /// The last page about gear.
    /// </summary>
    public string GearTab { get; set; } = "wear";

    /// <summary>
    /// The stage of the guide the shopping list is for, or null for the one of the character.
    /// </summary>
    public string? StageId { get; set; }

    /// <summary>
    /// The id of the offer that was tapped among the best upgrades, to show it first on the page of its slot.
    /// </summary>
    public string? OfferId { get; set; }

    /// <summary>
    /// The level the full set is for, or null for the one of the character.
    /// </summary>
    public int? SetLevel { get; set; }

    /// <summary>
    /// The stage of the guide the full set is for, or null for the one that fits its level.
    /// </summary>
    public string? SetStageId { get; set; }

    /// <summary>
    /// What the full set is made for.
    /// </summary>
    public Set.SetGoal SetGoal { get; set; }

    /// <summary>
    /// The skill whose damage counts for the full set, or null for the strongest one of the guide.
    /// </summary>
    public string? SetSkill { get; set; }

    /// <summary>
    /// How much item rarity the full set should have.
    /// </summary>
    public Set.SetRarity SetRarity { get; set; }

    /// <summary>
    /// Whether the full set may have uniques that the guide doesn't name.
    /// </summary>
    public bool IsTryingUniques { get; set; } = true;

    /// <summary>
    /// Whether the full set may use what the player has already.
    /// </summary>
    public bool IsUsingOwnGear { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the full set is for the passives and gems of the guide, also when the played character has its own.
    /// </summary>
    public bool IsSetForGuide { get; set; }

    /// <summary>
    /// The items of the full set that the player bought, by their ids.
    /// </summary>
    public HashSet<string> Bought { get; } = [];

    /// <summary>
    /// Whether the settings of the last full set were taken over after the start of the app.
    /// </summary>
    public bool IsSetRestored { get; set; }

    /// <summary>
    /// What was searched for on the price page.
    /// </summary>
    public string Search { get; set; } = "";

    /// <summary>
    /// The kind of items on the price page.
    /// </summary>
    public MarketCategory Category { get; set; } = MarketCategory.All[0];

    /// <summary>
    /// The amount in the currency converter.
    /// </summary>
    public decimal Amount { get; set; } = 1;

    /// <summary>
    /// The currency to convert from.
    /// </summary>
    public string From { get; set; } = ShopRates.Divine;

    /// <summary>
    /// The currency to convert to.
    /// </summary>
    public string To { get; set; } = ShopRates.Exalted;
}
