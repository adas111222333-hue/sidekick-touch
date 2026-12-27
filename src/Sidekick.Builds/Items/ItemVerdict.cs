namespace Sidekick.Builds.Items;

/// <summary>
/// What an item is worth for the guide the player follows.
/// </summary>
public sealed record ItemVerdict
{
    /// <summary>The short answer.</summary>
    public VerdictKind Kind { get; init; }

    /// <summary>One line for the player, e.g. "Good for your helmet: life, fire resistance. Missing: cold resistance".</summary>
    public string Summary { get; init; } = "";

    /// <summary>The item, or null when the text isn't one.</summary>
    public CopiedItem? Item { get; init; }

    /// <summary>The slots it could go in, the best first. Each weapon set is judged on its own.</summary>
    public IReadOnlyList<SlotVerdict> Slots { get; init; } = [];

    /// <summary>The best slot, or null.</summary>
    public SlotVerdict? Best => Slots.Count > 0 ? Slots[0] : null;

    /// <summary>Why a part of the build stops working with it in every slot it could go in, or null.</summary>
    public string? Misfit => Best?.Misfit;

    /// <summary>Why it can't be used yet, e.g. "Needs level 45, you are 38". Empty when it can.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];

    /// <summary>Set when a later stage of the guide wants it, e.g. "Keep it for Endgame: it is the build's unique".</summary>
    public string? KeepForLater { get; init; }
}
