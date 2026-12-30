using Sidekick.Builds.Engine;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// Says how good a character is, in one number. The resistances come first: without them everything else is lost to the first big hit.
/// </summary>
/// <param name="Goal">What the set is made for.</param>
/// <param name="Rarity">How much item rarity is worth.</param>
public sealed record SetRating(SetGoal Goal, SetRarity Rarity = SetRarity.None)
{
    /// <summary>
    /// The most fire, cold and lightning resistance without anything that raises it.
    /// </summary>
    public const double UsualLimit = 75;

    /// <summary>
    /// What a missing point of resistance costs. Ten of them are worth more than a third of the damage or the life.
    /// </summary>
    private const double ResistancePoint = 0.04;

    /// <summary>
    /// Most characters live with little chaos resistance, so it only decides between items that are about the same.
    /// </summary>
    private const double ChaosPoint = 0.002;

    /// <summary>
    /// Without the attributes an item can't be put on, or a gem stops working.
    /// </summary>
    private const double AttributePoint = 0.03;

    private const double SpiritPoint = 0.03;

    /// <summary>
    /// Everybody notices slow boots, but they are in none of the big numbers.
    /// </summary>
    private const double MovementWeight = 0.8;

    /// <summary>
    /// What the guide wants counts a bit on its own. It has a reason for things that no calculation shows.
    /// </summary>
    private const double GuideWeight = 0.08;

    /// <summary>
    /// What 1% of item rarity is worth.
    /// </summary>
    private double RarityPoint => Rarity switch { SetRarity.Some => 0.004, SetRarity.Lots => 0.012, _ => 0 };

    private double DamageWeight => Goal switch { SetGoal.Damage => 1.6, SetGoal.Toughness => 0.5, _ => 1 };

    private double ToughnessWeight => Goal switch { SetGoal.Damage => 0.5, SetGoal.Toughness => 1.6, _ => 1 };

    /// <summary>
    /// Rates a character.
    /// </summary>
    /// <param name="damage">The logarithm of its damage. Twice the damage is worth the same for a weak character as for a strong one.</param>
    /// <param name="hitPool">The logarithm of the damage it takes to kill it.</param>
    /// <param name="movement">The logarithm of its movement speed.</param>
    /// <param name="missing">What is missing.</param>
    /// <param name="score">The points of all items for the guide.</param>
    public double Get(double damage, double hitPool, double movement, SetShortage missing, double score) =>
        (DamageWeight * damage) + (ToughnessWeight * hitPool) + (MovementWeight * movement) + (GuideWeight * score / 100)
        - (ResistancePoint * missing.Elemental) - (ChaosPoint * missing.Chaos) - (AttributePoint * missing.Attributes) - (SpiritPoint * missing.Spirit);

    /// <summary>
    /// What an empty socket can bring: at least a cheap rune with 14% of one resistance.
    /// </summary>
    private const double SocketResistance = 14;

    /// <summary>
    /// The same when the resistances are fine already. Then it is life or defences.
    /// </summary>
    private const double SocketValue = 0.02;

    /// <summary>
    /// Gets the item rarity as points, like those for the guide.
    /// </summary>
    /// <param name="percent">The item rarity of an item in percent.</param>
    public double GetRarityScore(double percent) => 100 * RarityPoint * percent / GuideWeight;

    /// <summary>
    /// Rates a character that was added up.
    /// </summary>
    /// <param name="sum">Everything it has.</param>
    public double Get(SetChange sum)
    {
        var missing = sum.GetShortage();
        if (sum.Sockets <= 0) return Get(sum.Damage, sum.HitPool, sum.Movement, missing, sum.Score);

        // The runes come last, but the items can be chosen as if they were there.
        var filled = Math.Min(sum.Sockets, Math.Ceiling(missing.Elemental / SocketResistance));
        return Get(sum.Damage, sum.HitPool, sum.Movement, missing with { Elemental = Math.Max(0, missing.Elemental - (filled * SocketResistance)) }, sum.Score) + (SocketValue * (sum.Sockets - filled));
    }

    /// <summary>
    /// Rates a character whose numbers were worked out.
    /// </summary>
    /// <param name="numbers">The numbers.</param>
    /// <param name="score">The points of all items for the guide.</param>
    /// <param name="sockets">How many empty sockets it has for runes.</param>
    public double Get(CharacterNumbers numbers, double score, int sockets = 0) => Get(SetChange.Of(numbers) with { Score = score, Sockets = sockets });

    /// <summary>
    /// Rates a character as if it had everything it needs, which another item can still bring.
    /// </summary>
    /// <param name="numbers">The numbers.</param>
    /// <param name="score">The points of all items for the guide.</param>
    public double GetWithoutShortage(CharacterNumbers numbers, double score) => Get(GetLog(numbers.CombinedDamage), GetLog(numbers.HitPool), Math.Log(Math.Max(0.1, numbers.Movement)), default, score);

    /// <summary>
    /// Gets a logarithm that also works for nothing.
    /// </summary>
    /// <param name="value">The number.</param>
    public static double GetLog(double value) => Math.Log(Math.Max(1, value));
}
