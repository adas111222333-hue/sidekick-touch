namespace Sidekick.Builds.Advice;

/// <summary>
/// Something that gives spirit.
/// </summary>
/// <param name="Name">What it is, e.g. "Freythorn" or an item's name.</param>
/// <param name="Amount">How much.</param>
public sealed record SpiritSource(string Name, int Amount);
