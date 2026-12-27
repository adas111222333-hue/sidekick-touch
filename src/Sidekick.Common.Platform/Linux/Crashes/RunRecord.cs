namespace Sidekick.Common.Platform.Linux.Crashes;

/// <summary>
/// Is in a file as long as Sidekick runs. When it is still there but Sidekick isn't, it ended without a goodbye.
/// </summary>
/// <param name="ProcessId">The process.</param>
/// <param name="Boot">Which start of the computer it was. After another one, the computer was just turned off.</param>
/// <param name="Version">The version of Sidekick.</param>
/// <param name="StartedAt">When it was started.</param>
/// <param name="StartTicks">The start of the process as the system counts it, since process numbers are used again.</param>
internal sealed record RunRecord(int ProcessId, string Boot, string? Version, DateTime StartedAt, string StartTicks);
