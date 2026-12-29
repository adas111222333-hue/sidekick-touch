namespace Sidekick.Builds.Engine;

/// <summary>
/// What can be anointed on the worn amulet.
/// </summary>
/// <param name="Current">The passive it gives now, or null.</param>
/// <param name="Without">The numbers of the character without any anoint. Null when they weren't asked for.</param>
/// <param name="All">Every passive that isn't taken yet.</param>
public sealed record AnointChoices(string? Current, CharacterNumbers? Without, IReadOnlyList<ItemExtra> All);
