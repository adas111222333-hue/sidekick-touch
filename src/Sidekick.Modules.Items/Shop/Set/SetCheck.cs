namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What came out when the items of a set were looked at again.
/// </summary>
/// <param name="Sold">How many weren't on sale any more.</param>
/// <param name="Changed">How many have another price now.</param>
public sealed record SetCheck(int Sold, int Changed);
