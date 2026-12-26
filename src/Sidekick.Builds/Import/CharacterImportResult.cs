using Sidekick.Builds.Characters;

namespace Sidekick.Builds.Import;

/// <summary>
/// The result of importing the player's own character.
/// </summary>
/// <param name="Status">How it ended.</param>
/// <param name="Character">The character, only set on success. See <see cref="ICharacterTracker.ApplySnapshotAsync"/>.</param>
/// <param name="Message">What to tell the player, in simple words. Always set.</param>
/// <param name="Url">The link to open in the in-app browser for <see cref="ImportStatus.NeedsBrowser"/>.</param>
public sealed record CharacterImportResult(ImportStatus Status, CharacterSnapshot? Character, string Message, string? Url = null)
{
    /// <summary>True when there is a character.</summary>
    public bool IsSuccess => Status == ImportStatus.Success && Character != null;
}
