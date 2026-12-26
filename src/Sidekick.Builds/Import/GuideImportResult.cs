using Sidekick.Builds.Guides;

namespace Sidekick.Builds.Import;

/// <summary>
/// The result of importing a guide.
/// </summary>
/// <param name="Status">How it ended.</param>
/// <param name="Guide">The guide, only set on success. It is not saved yet, see <see cref="IBuildLibrary.SaveAsync"/>.</param>
/// <param name="Message">What to tell the player, in simple words. Always set.</param>
/// <param name="Url">The link to open in the in-app browser for <see cref="ImportStatus.NeedsBrowser"/>.</param>
public sealed record GuideImportResult(ImportStatus Status, BuildGuide? Guide, string Message, string? Url = null)
{
    /// <summary>True when there is a guide.</summary>
    public bool IsSuccess => Status == ImportStatus.Success && Guide != null;
}
