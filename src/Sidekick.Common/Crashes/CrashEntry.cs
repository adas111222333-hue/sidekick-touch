namespace Sidekick.Common.Crashes;

/// <summary>
/// A crash that was written down.
/// </summary>
/// <param name="Path">The path of its file.</param>
/// <param name="Time">When it happened, or when it was found.</param>
/// <param name="Title">What stopped, in a few words.</param>
public sealed record CrashEntry(string Path, DateTime Time, string Title);
