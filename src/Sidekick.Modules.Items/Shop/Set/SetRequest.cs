using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Sidekick.Builds.Characters;
using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Items.Shop.Set;

/// <summary>
/// What a full set is wanted for.
/// </summary>
/// <param name="Guide">The guide, which doesn't have to be for the character that is played.</param>
/// <param name="StageId">The stage, or null for the one that fits the level.</param>
/// <param name="Level">The level that wears it.</param>
/// <param name="Budget">The money in Exalted Orbs.</param>
/// <param name="Goal">What it is made for.</param>
/// <param name="Own">The gear the player has already and wants to use where it is good enough, or nothing.</param>
public sealed record SetRequest(BuildGuide Guide, string? StageId, int Level, double Budget, SetGoal Goal, IReadOnlyDictionary<GearSlot, string> Own)
{
    /// <summary>
    /// Gets the character that is played when it can play this build, or null.
    /// </summary>
    public CharacterState? Played { get; init; }

    /// <summary>
    /// Gets a value indicating whether the set is for the passives, gems and jewels of <see cref="Played"/>, and not for those of the guide.
    /// </summary>
    public bool IsPlayed { get; init; }

    /// <summary>
    /// Gets the skill whose damage counts, or null for the strongest one of the guide.
    /// </summary>
    public string? MainSkill { get; init; }

    /// <summary>
    /// The skill of the other weapon set that counts as well. Empty for none, null for the best one.
    /// </summary>
    public string? OtherSkill { get; init; }

    /// <summary>
    /// Gets how much item rarity is wanted.
    /// </summary>
    public SetRarity Rarity { get; init; }

    /// <summary>
    /// Gets a value indicating whether uniques that the guide doesn't name may be in the set.
    /// </summary>
    public bool IsTryingUniques { get; init; } = true;

    /// <summary>
    /// Gets the money as the player typed it in. What it is worth in Exalted Orbs changes every day, and that alone is no reason to start again.
    /// </summary>
    public decimal? Money { get; init; }

    /// <summary>
    /// Gets the currency of the money.
    /// </summary>
    public string? Currency { get; init; }

    /// <summary>
    /// Gets the money as a text, to see whether the player typed in something else.
    /// </summary>
    public string MoneyText => Money is { } money ? string.Create(CultureInfo.InvariantCulture, $"{money:0.##} {Currency}") : string.Create(CultureInfo.InvariantCulture, $"{Budget:0}");

    /// <summary>
    /// Gets a short text that is another one as soon as anything changed that can lead to another set. It is the same after a restart.
    /// </summary>
    /// <param name="stageId">The stage that is used.</param>
    public string GetKey(string stageId)
    {
        var text = new StringBuilder();
        text.AppendJoin('|', Guide.Id, stageId, Level, MoneyText, Goal, Rarity, IsTryingUniques, IsPlayed, Played?.Code, Played?.Passives.Count);

        // Which of the two skills is the main one makes no difference for what is good.
        text.AppendJoin('|', new[] { MainSkill ?? "auto", OtherSkill ?? "auto" }.Order(StringComparer.Ordinal));
        foreach (var (slot, item) in Own.OrderBy(x => x.Key).Concat((Played?.Equipment ?? new Dictionary<GearSlot, string>()).OrderBy(x => x.Key))) text.Append('|').Append(slot).Append(item);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }
}
