using Sidekick.Game.Enums;
namespace Sidekick.Game.Parser.Trade.Requests.Filters;

public enum StatType
{
    [EnumValue("and")]
    And,

    [EnumValue("count")]
    Count,

    [EnumValue("weight2")]
    WeightedSum,

    /// <summary>
    /// The sum of the stats, each with its own weight. The trade site only does this for players who signed in.
    /// </summary>
    [EnumValue("weight")]
    Weight,
}
