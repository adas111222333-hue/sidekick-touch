using Sidekick.Builds.Engine;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What an item changes, in numbers that can be added up.
/// </summary>
/// <param name="Damage">The logarithm of the damage of both weapon sets.</param>
/// <param name="HitPool">The logarithm of the toughness.</param>
/// <param name="Movement">The logarithm of the movement speed.</param>
/// <param name="Fire">Fire resistance without its limit.</param>
/// <param name="Cold">Cold resistance without its limit.</param>
/// <param name="Lightning">Lightning resistance without its limit.</param>
/// <param name="Chaos">Chaos resistance without its limit.</param>
/// <param name="Attributes">The attributes that are missing.</param>
/// <param name="Spirit">The spirit that is left.</param>
/// <param name="Score">The points for the guide and everything else that is in no number.</param>
/// <param name="Price">The price in Exalted Orbs.</param>
/// <param name="Cost">What speaks against the items, see <see cref="SetCosts"/>.</param>
/// <param name="Sockets">How many empty sockets can take a rune with a resistance.</param>
public readonly record struct SetChange(double Damage, double HitPool, double Movement, double Fire, double Cold, double Lightning, double Chaos, double Attributes, double Spirit, double Score, double Price, double Cost, int Sockets)
{
    /// <summary>
    /// Gets the numbers of a character.
    /// </summary>
    /// <param name="numbers">Its numbers.</param>
    public static SetChange Of(CharacterNumbers numbers) => new(
        SetRating.GetLog(numbers.CombinedDamage),
        SetRating.GetLog(numbers.HitPool),
        Math.Log(Math.Max(0.1, numbers.Movement)),
        numbers.FireTotal,
        numbers.ColdTotal,
        numbers.LightningTotal,
        numbers.ChaosTotal,
        numbers.Strength + numbers.Dexterity + numbers.Intelligence,
        numbers.FreeSpirit,
        0,
        0,
        0,
        0);

    /// <summary>
    /// Gets the difference between two characters.
    /// </summary>
    /// <param name="before">The one before.</param>
    /// <param name="numbers">The numbers of the one after.</param>
    public static SetChange Between(SetChange before, CharacterNumbers numbers)
    {
        var after = Of(numbers);
        return new SetChange(
            after.Damage - before.Damage,
            after.HitPool - before.HitPool,
            after.Movement - before.Movement,
            after.Fire - before.Fire,
            after.Cold - before.Cold,
            after.Lightning - before.Lightning,
            after.Chaos - before.Chaos,
            after.Attributes - before.Attributes,
            after.Spirit - before.Spirit,
            0,
            0,
            0,
            0);
    }

    /// <summary>
    /// Adds two of them up.
    /// </summary>
    /// <param name="one">The one.</param>
    /// <param name="other">The other.</param>
    public static SetChange operator +(SetChange one, SetChange other) => new(
        one.Damage + other.Damage,
        one.HitPool + other.HitPool,
        one.Movement + other.Movement,
        one.Fire + other.Fire,
        one.Cold + other.Cold,
        one.Lightning + other.Lightning,
        one.Chaos + other.Chaos,
        one.Attributes + other.Attributes,
        one.Spirit + other.Spirit,
        one.Score + other.Score,
        one.Price + other.Price,
        one.Cost + other.Cost,
        one.Sockets + other.Sockets);

    /// <summary>
    /// Gets what is still missing.
    /// </summary>
    public SetShortage GetShortage() => new(
        Math.Max(0, SetRating.UsualLimit - Fire) + Math.Max(0, SetRating.UsualLimit - Cold) + Math.Max(0, SetRating.UsualLimit - Lightning),
        Math.Max(0, SetRating.UsualLimit - Chaos),
        Math.Max(0, Attributes),
        Math.Max(0, -Spirit));
}
