namespace Sidekick.Apis.Common.Limiter;

/// <summary>
/// The limits of a site with the requests that still count, to go on with them after a restart.
/// </summary>
/// <param name="Policies">The policy of each part of the site.</param>
/// <param name="Rules">The limits.</param>
public sealed record SavedLimits(IReadOnlyDictionary<string, string> Policies, IReadOnlyList<SavedLimit> Rules);
