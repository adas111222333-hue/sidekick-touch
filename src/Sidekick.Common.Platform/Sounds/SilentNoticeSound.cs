using Sidekick.Common.Notices;

namespace Sidekick.Common.Platform.Sounds;

/// <summary>
/// Stands in where there is no way to play a sound.
/// </summary>
public sealed class SilentNoticeSound : INoticeSound
{
    /// <inheritdoc/>
    public bool IsAvailable => false;

    /// <inheritdoc/>
    public void Play(NoticeKind kind)
    {
    }
}
