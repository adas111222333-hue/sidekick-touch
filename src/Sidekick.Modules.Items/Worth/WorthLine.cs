namespace Sidekick.Modules.Items.Worth;

/// <summary>
/// A stat on an item that somebody rolled. Those of its base and of runes don't count, everybody has them.
/// </summary>
/// <param name="Text">The line.</param>
/// <param name="Key">The line without numbers.</param>
/// <param name="Value">Its number, or null.</param>
internal sealed record WorthLine(string Text, string Key, double? Value);
