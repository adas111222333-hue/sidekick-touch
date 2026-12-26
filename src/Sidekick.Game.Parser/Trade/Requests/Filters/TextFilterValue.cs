namespace Sidekick.Game.Parser.Trade.Requests.Filters;

/// <summary>
/// A filter of the trade site with a text to type in.
/// </summary>
/// <param name="Input">The text.</param>
public sealed record TextFilterValue(string Input);
