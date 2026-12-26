using Sidekick.Builds.Items;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The four resistances in percent, of a character or an item.
/// </summary>
/// <param name="Fire">Fire resistance.</param>
/// <param name="Cold">Cold resistance.</param>
/// <param name="Lightning">Lightning resistance.</param>
/// <param name="Chaos">Chaos resistance.</param>
public readonly record struct ResistanceValues(int Fire, int Cold, int Lightning, int Chaos)
{
    /// <summary>What an item gives.</summary>
    /// <param name="item">The item, or null for an empty slot.</param>
    public static ResistanceValues Of(CopiedItem? item) => item?.Numbers is { } numbers ? new(numbers.FireResistance, numbers.ColdResistance, numbers.LightningResistance, numbers.ChaosResistance) : default;

    /// <summary>Adds two together.</summary>
    /// <param name="first">The first.</param>
    /// <param name="second">The second.</param>
    public static ResistanceValues operator +(ResistanceValues first, ResistanceValues second) => new(first.Fire + second.Fire, first.Cold + second.Cold, first.Lightning + second.Lightning, first.Chaos + second.Chaos);

    /// <summary>Takes one away from the other.</summary>
    /// <param name="first">The first.</param>
    /// <param name="second">What is taken away.</param>
    public static ResistanceValues operator -(ResistanceValues first, ResistanceValues second) => new(first.Fire - second.Fire, first.Cold - second.Cold, first.Lightning - second.Lightning, first.Chaos - second.Chaos);

    /// <summary>All four with their names, for lists.</summary>
    public IReadOnlyList<(string Name, int Value)> GetAll() => [("Fire", Fire), ("Cold", Cold), ("Lightning", Lightning), ("Chaos", Chaos)];
}
