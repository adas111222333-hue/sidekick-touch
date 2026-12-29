using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;
using Sidekick.Modules.Items.Extras;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// A picked set in a file, with ids in place of the items.
/// </summary>
/// <param name="Items">The id of the item in each slot, or null for an empty one.</param>
/// <param name="Profile">The numbers of the character.</param>
/// <param name="Rating">How good it is.</param>
/// <param name="Options">The other choices of each slot.</param>
public sealed record SetFilePick(IReadOnlyDictionary<GearSlot, string?> Items, DamageProfile Profile, double Rating, IReadOnlyDictionary<GearSlot, IReadOnlyList<SetFileOption>> Options)
{
    /// <summary>
    /// The runes and the anoint.
    /// </summary>
    public ExtraPlan? Extras { get; init; }

    /// <summary>
    /// The numbers without them.
    /// </summary>
    public CharacterNumbers? Bare { get; init; }

    /// <summary>
    /// Creates it from a set.
    /// </summary>
    /// <param name="set">The set.</param>
    public static SetFilePick From(GearSet set) => new(
        set.Items.ToDictionary(x => x.Key, x => x.Value?.Id),
        set.Profile,
        set.Rating,
        set.Options.ToDictionary(x => x.Key, x => (IReadOnlyList<SetFileOption>)x.Value.Where(y => y.Item != null).Select(y => new SetFileOption(y.Item!.Id, y.Numbers, y.Points)).ToList())) { Extras = set.Extras, Bare = set.Bare };

    /// <summary>
    /// Gets the set again.
    /// </summary>
    /// <param name="items">All items by their ids.</param>
    public GearSet ToSet(IReadOnlyDictionary<string, SetItem> items) => new(
        Items.ToDictionary(x => x.Key, x => x.Value == null ? null : items.GetValueOrDefault(x.Value)),
        Profile,
        Rating,
        Options.ToDictionary(x => x.Key, x => (IReadOnlyList<SetOption>)x.Value.Where(y => items.ContainsKey(y.Id)).Select(y => new SetOption(x.Key, items[y.Id], y.Numbers) { Points = y.Points }).ToList())) { Extras = Extras, Bare = Bare };
}
