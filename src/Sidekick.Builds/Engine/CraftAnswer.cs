namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer to what can be added to an item.
/// </summary>
internal sealed record CraftAnswer : EngineAnswer
{
    /// <summary>The slot in the words of Path of Building, or null.</summary>
    public string? Place { get; init; }

    /// <summary>The numbers of the character now.</summary>
    public CharacterNumbers? Now { get; init; }

    /// <summary>The numbers with the item as it is.</summary>
    public CharacterNumbers? With { get; init; }

    /// <summary>The prefixes it has.</summary>
    public int Prefixes { get; init; }

    /// <summary>The suffixes it has.</summary>
    public int Suffixes { get; init; }

    /// <summary>How many of each it can have.</summary>
    public double Most { get; init; }

    /// <summary>True when a line of the item is unknown.</summary>
    public bool IsGuess { get; init; }

    /// <summary>What can be added by chance.</summary>
    public IReadOnlyList<Entry> Modifiers { get; init; } = [];

    /// <summary>What fits the empty sockets.</summary>
    public IReadOnlyList<Entry> Runes { get; init; } = [];

    /// <summary>What adds a modifier for sure.</summary>
    public IReadOnlyList<Entry> Essences { get; init; } = [];

    /// <summary>
    /// One thing that can be added.
    /// </summary>
    internal sealed record Entry
    {
        /// <summary>"Prefix" or "Suffix".</summary>
        public string Type { get; init; } = "";

        /// <summary>The group.</summary>
        public string Group { get; init; } = "";

        /// <summary>The tier.</summary>
        public int Tier { get; init; }

        /// <summary>The level.</summary>
        public int Level { get; init; }

        /// <summary>The name of the rune or the essence.</summary>
        public string Name { get; init; } = "";

        /// <summary>What it says.</summary>
        public string Text { get; init; } = "";

        /// <summary>How many are needed.</summary>
        public int Count { get; init; } = 1;

        /// <summary>The numbers of the character with it, or null when they were not worked out.</summary>
        public CharacterNumbers? Numbers { get; init; }
    }
}
