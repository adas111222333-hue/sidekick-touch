using Sidekick.Builds;
using Sidekick.Builds.Models;

namespace Sidekick.Modules.Builds;

/// <summary>
/// Remembers the picked items as worn.
/// </summary>
/// <param name="buildSession">Knows the character.</param>
public sealed class GearCollector(IBuildSession buildSession) : IItemCollector
{
    /// <inheritdoc/>
    public string Items => "each item you wear";

    /// <inheritdoc/>
    public string Page => "/build/gear";

    /// <inheritdoc/>
    public async Task<string> AddAsync(string text) => await buildSession.EquipAsync(text) is { } slot ? $"Saved: {slot.GetName()}" : "That can't be worn";
}
