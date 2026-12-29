using Sidekick.Builds.Engine;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What a character lacks.
/// </summary>
/// <param name="Elemental">Points of fire, cold and lightning resistance up to the limit, added up.</param>
/// <param name="Chaos">Points of chaos resistance up to the limit.</param>
/// <param name="Attributes">Points of strength, dexterity and intelligence for the gear and the gems, added up.</param>
/// <param name="Spirit">Spirit for the skills.</param>
public readonly record struct SetShortage(double Elemental, double Chaos, double Attributes, double Spirit)
{
    /// <summary>
    /// Gets what a character lacks.
    /// </summary>
    /// <param name="numbers">Its numbers.</param>
    public static SetShortage Of(CharacterNumbers numbers) => new(
        Math.Max(0, SetRating.UsualLimit - numbers.FireTotal) + Math.Max(0, SetRating.UsualLimit - numbers.ColdTotal) + Math.Max(0, SetRating.UsualLimit - numbers.LightningTotal),
        Math.Max(0, SetRating.UsualLimit - numbers.ChaosTotal),
        numbers.Strength + numbers.Dexterity + numbers.Intelligence,
        Math.Max(0, -numbers.FreeSpirit));
}
