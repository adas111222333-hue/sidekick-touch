namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// What an item is good for, with everything needed to look for others like it.
/// </summary>
/// <param name="Item">The item.</param>
/// <param name="Use">Who would pay the most for it.</param>
/// <param name="Score">How good it is for them, from 0 to 100.</param>
/// <param name="Parts">What it does for them, the best first.</param>
/// <param name="Keys">The parts that make the price.</param>
internal sealed record WorthReading(WorthItem Item, ItemUse Use, double Score, IReadOnlyList<WorthPart> Parts, IReadOnlyList<WorthPart> Keys);
