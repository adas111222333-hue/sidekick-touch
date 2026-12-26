namespace Sidekick.Builds.Characters;

/// <summary>
/// Data of <see cref="ICharacterTracker.Changed"/>.
/// </summary>
/// <param name="character">The character after the change.</param>
/// <param name="change">What changed.</param>
public sealed class CharacterChangedEventArgs(CharacterState character, CharacterChange change) : EventArgs
{
    /// <summary>The character after the change.</summary>
    public CharacterState Character { get; } = character;

    /// <summary>What changed.</summary>
    public CharacterChange Change { get; } = change;
}
