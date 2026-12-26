namespace Sidekick.Builds.Campaign;

/// <summary>
/// The point in the campaign from which resistances are lower.
/// </summary>
/// <param name="AfterAct">The act that has to be finished.</param>
/// <param name="ElementalTotal">What is taken from fire, cold and lightning resistance from then on, as the total (e.g. -20), not on top of the last one.</param>
/// <param name="ChaosTotal">The same for chaos resistance.</param>
/// <param name="Text">A short text for the player.</param>
public sealed record ResistancePenalty(int AfterAct, int ElementalTotal, int ChaosTotal, string Text);
