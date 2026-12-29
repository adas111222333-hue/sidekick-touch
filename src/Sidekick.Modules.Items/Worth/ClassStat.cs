namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// A stat that items of a class can have.
/// </summary>
/// <param name="Text">The stat as the game data writes it.</param>
/// <param name="Ids">Its numbers on the trade site. Some have one for the item alone and one for the whole character.</param>
/// <param name="Top">The best single roll.</param>
/// <param name="Highest">The best with all mods for it together.</param>
internal sealed record ClassStat(string Text, IReadOnlyList<long> Ids, double Top, double Highest);
