namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Something the player bought for the full set. It stays, also when the set is picked for other money, another level or another stage.
/// </summary>
/// <param name="Item">The item.</param>
/// <param name="GuideId">The guide it was bought for. For another one it is only a choice.</param>
/// <param name="Money">What the player had typed in as money back then. As soon as that is something else, the item is paid and costs nothing more.</param>
public sealed record SetBought(SetFileItem Item, string GuideId, string Money);
