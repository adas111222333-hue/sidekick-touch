namespace Sidekick.Builds.Engine;

/// <summary>
/// The answer to what else can be done with the worn items.
/// </summary>
internal sealed record ExtrasAnswer : EngineAnswer
{
    /// <summary>The items with empty sockets.</summary>
    public IReadOnlyList<Place> Places { get; init; } = [];

    /// <summary>The passive the amulet gives now.</summary>
    public string? Current { get; init; }

    /// <summary>The numbers without an anoint.</summary>
    public CharacterNumbers? Numbers { get; init; }

    /// <summary>The passives that can be anointed.</summary>
    public IReadOnlyList<Entry> Anoints { get; init; } = [];

    /// <summary>The uniques that were tried.</summary>
    public IReadOnlyList<Unique> Uniques { get; init; } = [];

    /// <summary>An item with empty sockets.</summary>
    internal sealed record Place
    {
        /// <summary>The slot in the words of Path of Building.</summary>
        public string Slot { get; init; } = "";

        /// <summary>How many sockets are empty.</summary>
        public int Empty { get; init; }

        /// <summary>The numbers as it is.</summary>
        public CharacterNumbers? Numbers { get; init; }

        /// <summary>What fits.</summary>
        public IReadOnlyList<Entry> Runes { get; init; } = [];
    }

    /// <summary>One thing that can be added.</summary>
    internal sealed record Entry
    {
        /// <summary>The name.</summary>
        public string Name { get; init; } = "";

        /// <summary>What it does.</summary>
        public string Text { get; init; } = "";

        /// <summary>How many an item can have.</summary>
        public int Count { get; init; } = 1;

        /// <summary>What it is made of.</summary>
        public IReadOnlyList<string> Needs { get; init; } = [];

        /// <summary>The numbers with it.</summary>
        public CharacterNumbers? Numbers { get; init; }
    }

    /// <summary>A unique in a slot.</summary>
    internal sealed record Unique
    {
        /// <summary>The slot in the words of Path of Building.</summary>
        public string Slot { get; init; } = "";

        /// <summary>The name.</summary>
        public string Name { get; init; } = "";

        /// <summary>Its base.</summary>
        public string Base { get; init; } = "";

        /// <summary>What it says.</summary>
        public IReadOnlyList<string> Lines { get; init; } = [];

        /// <summary>The numbers with it.</summary>
        public CharacterNumbers? Numbers { get; init; }
    }
}
