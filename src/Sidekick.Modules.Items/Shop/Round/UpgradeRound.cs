using System.Globalization;
using Sidekick.Builds.Advice;
using Sidekick.Builds.Engine;
using Sidekick.Builds.Models;
using Sidekick.Common.Extensions;
using Sidekick.Common.Notices;
using Sidekick.Common.Settings;
using Sidekick.Modules.Items.Upgrades;

namespace Sidekick.Modules.Items.Shop.Round;

/// <summary>
/// Goes through the gear slots to find where money helps the most. It keeps what it found, so a look at an offer or the game loses nothing.
/// </summary>
/// <param name="finder">Looks for upgrades in a slot.</param>
/// <param name="affordable">Finds something else for uniques that cost too much.</param>
/// <param name="settings">Has what the player chose for each slot.</param>
public sealed class UpgradeRound(UpgradeFinder finder, AffordableChoice affordable, IDamageEngine engine, ISettingsService settings, ShopRunner runner, NoticeBoard notices)
{
    /// <summary>
    /// A slot with more than this is fine for now.
    /// </summary>
    private const int GoodEnough = 90;

    private readonly Lock gate = new();

    private Dictionary<GearSlot, SlotUpgrade> found = [];

    private string? subject;

    /// <summary>
    /// Raised when anything changed.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Gets what goes through the slots. It doesn't belong to a page, so it goes on while the player plays.
    /// </summary>
    public ShopRunner Runner => runner;

    /// <summary>
    /// Gets the slot it looks at now, or null.
    /// </summary>
    public GearSlot? Current { get; private set; }

    /// <summary>
    /// Looks at all slots that are left.
    /// </summary>
    /// <param name="advice">The advice for the character.</param>
    /// <param name="budget">The money in Exalted Orbs.</param>
    public async Task RunAsync(BuildAdvice advice, int budget)
    {
        if (runner.IsRunning) return;

        runner.Changed += Raise;
        try
        {
            var left = GetSlots(advice).Where(x => !IsDone(x)).ToList();
            await runner.RunAsync(left, x => x.GetName(), (slot, token) =>
            {
                Current = slot;
                return Task.Run(() => FindAsync(advice, slot, budget, token), token);
            });
            if (left.Count > 1 && left.All(IsDone) && Results.FirstOrDefault(x => x.Best != null) is { Best: { } best } first)
            {
                notices.Add(new Notice(NoticeKind.Done, $"Best upgrade: {first.Slot.GetName()}", $"{best.Item?.Name ?? best.Result.Item.Name}{(best.Effect != null ? $", {best.Effect.Summary}" : "")}", $"/gear/wear/{first.Slot}"));
            }
        }
        finally
        {
            Current = null;
            runner.Changed -= Raise;
            Raise();
        }

        void Raise() => Changed?.Invoke();
    }

    /// <summary>
    /// Gets what was found, the best use of money first.
    /// </summary>
    public IReadOnlyList<SlotUpgrade> Results
    {
        get
        {
            lock (gate)
            {
                return found.Values.OrderByDescending(x => x.Value).ToList();
            }
        }
    }

    /// <summary>
    /// When the last slot was looked at, or null.
    /// </summary>
    public DateTimeOffset? At { get; private set; }

    /// <summary>
    /// The slots worth looking at, those that are furthest behind first.
    /// </summary>
    /// <param name="advice">The character and its build.</param>
    public static IReadOnlyList<GearSlot> GetSlots(BuildAdvice advice) => advice.Gear.FurthestBehind
        .Concat(advice.Gear.Slots.Where(x => x.Wanted.Count > 0 && x.Score is null or < GoodEnough).Select(x => x.Slot))
        .Where(UpgradeFinder.CanFind)

        // The character has no third set or ring when the guide doesn't use it, and then there is nothing to buy for it.
        .Where(x => x is not (GearSlot.Weapon3 or GearSlot.Offhand3 or GearSlot.Ring3) || advice.Stage.GetGear(x).Any())
        .Distinct()
        .ToList();

    /// <summary>
    /// Forgets what was found for another character, stage, gear or amount of money.
    /// </summary>
    /// <param name="advice">The character and its build.</param>
    /// <param name="budget">The money in Exalted Orbs.</param>
    public void Prepare(BuildAdvice advice, int? budget)
    {
        var next = string.Create(CultureInfo.InvariantCulture, $"{advice.Character.Id}|{advice.Guide.Id}|{advice.Stage.Id}|{budget}|{string.Join('|', advice.Character.Equipment.OrderBy(x => x.Key).Select(x => x.Value)).GetDeterministicHashCode()}");
        lock (gate)
        {
            if (subject == next) return;

            subject = next;
            found = [];
            At = null;
        }

        // What is on its way is for the old gear or the old money.
        runner.Stop();
    }

    /// <summary>
    /// Whether a slot was looked at already.
    /// </summary>
    /// <param name="slot">The slot.</param>
    public bool IsDone(GearSlot slot)
    {
        lock (gate)
        {
            return found.ContainsKey(slot);
        }
    }

    /// <summary>
    /// Looks at one slot.
    /// </summary>
    /// <param name="advice">The character and its build.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="budget">The money in Exalted Orbs, or null for any price.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    public async Task FindAsync(BuildAdvice advice, GearSlot slot, int? budget, CancellationToken cancellationToken)
    {
        var start = subject;
        var options = (await settings.GetObjectAsync<Dictionary<string, UpgradeOptions>>(TouchSettingKeys.UpgradeOptions))?.GetValueOrDefault(slot.ToString()) ?? new UpgradeOptions();
        var (choice, tooExpensive) = await affordable.GetAsync(slot, options, advice, budget, cancellationToken);
        options.Choice ??= choice;
        var result = await finder.FindAsync(slot, budget, options, advice, cancellationToken);
        if (await engine.CompareAsync([.. result.Offers.Select(x => x.Text)], cancellationToken) is { } effects)
        {
            result = result with { Offers = [.. result.Offers.Zip(effects, (offer, places) => offer with { Effect = places.FirstOrDefault(x => x.Slot == slot)?.Change })] };
        }

        var worn = advice.Gear.Slots.FirstOrDefault(x => x.Slot == slot);
        var upgrade = Create(slot, worn, result, GetWeight(slot, advice)) with { TooExpensive = tooExpensive };
        lock (gate)
        {
            // The player can have changed the money or put something on while this was on its way.
            if (cancellationToken.IsCancellationRequested || subject != start) return;

            found[slot] = upgrade;
            At = DateTimeOffset.Now;
        }
    }

    /// <summary>
    /// Takes what a search found for a slot, without what is no upgrade.
    /// </summary>
    private static SlotUpgrade Create(GearSlot slot, GearSlotAdvice? worn, UpgradeResult result, double weight)
    {
        // Uniques are rated by the guide and not by their stats, and so is what is worn then.
        var isUnique = result.WornScore == null && result.Offers.Any(x => x.Item?.IsUnique == true);
        var better = result.Offers.Where(x => x.IsWorthIt != false && x.Price != null).ToList();
        return new SlotUpgrade
        {
            Slot = slot,
            Worn = worn?.Equipped?.Name,
            WornScore = result.WornScore ?? (isUnique ? worn?.Score ?? 0 : 0),
            Weight = weight,
            Offers = result.IsWornDamageUnknown && better.All(x => x.Effect == null) ? [] : UpgradeRanker.Sort(better, UpgradeSort.Value),
            Problem = result switch
            {
                { Problem: { } problem } => problem,
                { IsWornDamageUnknown: true } when result.Offers.All(x => x.Effect == null) => "I don't know how much damage your weapon does. Price check it once in the game and tap \"I wear this\".",
                { Offers.Count: 0 } => "Nothing on sale for this money.",
                _ when better.Count == 0 => "Yours is better than what this money buys.",
                _ => null,
            },
        };
    }

    /// <summary>
    /// The author's order counts most. Without one the weapon comes first, it is the damage of most builds. The Gear page sorts the same way.
    /// </summary>
    private static double GetWeight(GearSlot slot, BuildAdvice advice)
    {
        var priority = advice.Stage.GearPriority.ToList();
        var place = priority.IndexOf(slot);
        if (place >= 0) return 1.5 - (0.5 * place / priority.Count);

        return slot == GearSlot.Weapon1 ? 1.4 : slot == GearSlot.Weapon2 ? 1.1 : 1;
    }
}
