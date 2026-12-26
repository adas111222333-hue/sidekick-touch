using Sidekick.Builds.Campaign;

namespace Sidekick.Builds.Advice;

/// <summary>
/// A campaign reward with where it stands.
/// </summary>
/// <param name="Reward">The reward.</param>
/// <param name="IsDone">True when the character has it.</param>
/// <param name="PickedOption">The option the character picked, when there is a choice.</param>
/// <param name="GuideOption">The option the guide's author picks, when there is a choice and the guide says so.</param>
/// <param name="IsHere">True when it is in the area the character is in.</param>
/// <param name="IsPassed">True when the character is already further in the campaign.</param>
/// <param name="IsAssumed">True when nothing says that the character has it, but its act is over and the player didn't say otherwise.</param>
public sealed record CampaignRewardAdvice(CampaignReward Reward, bool IsDone, int? PickedOption, int? GuideOption, bool IsHere, bool IsPassed, bool IsAssumed);
