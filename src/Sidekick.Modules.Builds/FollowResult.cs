namespace Sidekick.Modules.Builds;

/// <summary>
/// What happened after the player gave a build or a character.
/// </summary>
/// <param name="IsSuccess">Whether it worked.</param>
/// <param name="Message">What to tell the player.</param>
/// <param name="IsCharacter">Whether it was a character, and not a build.</param>
public sealed record FollowResult(bool IsSuccess, string Message, bool IsCharacter);
