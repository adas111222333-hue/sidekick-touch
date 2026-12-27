using Sidekick.Builds.Data;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Advice;

/// <summary>
/// The ids of steps. They are saved when the player ticks a step, so they must not change between versions.
/// </summary>
internal static class StepIds
{
    /// <summary>Passives to give back.</summary>
    public const string Refund = "refund";

    /// <summary>A skill gem to cut.</summary>
    /// <param name="gem">The gem id or name.</param>
    public static string Gem(string gem) => $"gem:{gem}";

    /// <summary>A better version of a skill gem.</summary>
    /// <param name="gem">The gem id.</param>
    /// <param name="level">The gem level.</param>
    public static string Upgrade(string gem, int level) => $"upgrade:{gem}:{level}";

    /// <summary>A support gem in a skill.</summary>
    /// <param name="skill">The id or name of the skill.</param>
    /// <param name="support">The id or name of the support.</param>
    public static string Support(string skill, string support) => $"support:{skill}:{support}";

    /// <summary>A skill to bind to a weapon set.</summary>
    /// <param name="skill">The id or name of the skill.</param>
    /// <param name="weaponSet">The weapon set.</param>
    public static string SkillSet(string skill, int weaponSet) => $"set:{weaponSet}:{skill}";

    /// <summary>A passive to take.</summary>
    /// <param name="node">The last passive of the way.</param>
    /// <param name="weaponSet">The weapon set.</param>
    public static string Passive(int node, int weaponSet) => $"passive:{weaponSet}:{node}";

    /// <summary>A wanted item that the player says the character has.</summary>
    /// <param name="slot">The slot, or "jewel".</param>
    /// <param name="name">The name in any spelling.</param>
    public static string Item(string slot, string name) => $"item:{slot}:{NameKey.Of(name)}";

    /// <summary>Runes for an item. Another item in the slot has empty sockets again, so its name belongs to the id.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="item">The name of the worn item.</param>
    public static string Runes(GearSlot slot, string item) => $"runes:{slot}:{NameKey.Of(item)}";

    /// <summary>An anointment.</summary>
    /// <param name="notable">The notable.</param>
    public static string Anoint(string notable) => $"anoint:{NameKey.Of(notable)}";

    /// <summary>A campaign reward.</summary>
    /// <param name="reward">The reward id.</param>
    public static string Reward(string reward) => $"reward:{reward}";

    /// <summary>Marks a campaign reward the player says the character doesn't have, although its act is over.</summary>
    /// <param name="reward">The reward id.</param>
    public static string Skipped(string reward) => $"skipped:{reward}";

    /// <summary>An ascendancy trial.</summary>
    /// <param name="step">The number of the trial.</param>
    public static string Trial(int step) => $"trial:{step}";
}
