namespace Sidekick.Modules.Items.Shop.List;

/// <summary>
/// What a stage of the guide still costs.
/// </summary>
/// <param name="Price">The known prices together, in Exalted Orbs.</param>
/// <param name="IsComplete">Whether everything that is missing has a price.</param>
public sealed record StageCost(decimal Price, bool IsComplete);
