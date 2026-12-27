using Sidekick.Common.Platform;

namespace Sidekick.Modules.Items.Toolbox;

/// <summary>
/// Tells the chat hotkeys who wrote to the player last. The original one knows the log of the game only on Windows, so commands with "@last" did
/// nothing on Linux.
/// </summary>
/// <param name="reader">Reads the log.</param>
public sealed class LogWhisperProvider(WhisperReader reader) : IGameLogProvider
{
    /// <inheritdoc/>
    public string? GetLatestWhisper() => reader.Read(1).FirstOrDefault()?.Name;
}
