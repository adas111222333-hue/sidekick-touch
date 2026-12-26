namespace Sidekick.Builds.Campaign;

/// <summary>
/// One of the choices at a reward.
/// </summary>
/// <param name="Text">What it gives, in short words.</param>
/// <param name="Values">The same as numbers.</param>
public sealed record RewardOption(string Text, RewardValues Values);
