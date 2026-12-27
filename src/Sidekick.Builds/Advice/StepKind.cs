namespace Sidekick.Builds.Advice;

/// <summary>
/// What a step is about, for icons and to open the right tab.
/// </summary>
public enum StepKind
{
    /// <summary>Cut a skill gem.</summary>
    SkillGem,

    /// <summary>Cut a higher level of a skill gem that is in use.</summary>
    GemUpgrade,

    /// <summary>Cut a support gem and put it in a skill.</summary>
    SupportGem,

    /// <summary>Cut or switch on a spirit gem.</summary>
    SpiritGem,

    /// <summary>More spirit is used than there is, or there is spirit left.</summary>
    Spirit,

    /// <summary>Take passives.</summary>
    Passive,

    /// <summary>Take passives with weapon set points.</summary>
    WeaponSetPassive,

    /// <summary>Take ascendancy passives.</summary>
    AscendancyPassive,

    /// <summary>A permanent campaign reward in this area or close by.</summary>
    CampaignReward,

    /// <summary>An ascendancy trial that can be done now.</summary>
    AscendancyTrial,

    /// <summary>More strength, dexterity or intelligence is needed.</summary>
    Attributes,

    /// <summary>A gear slot that is far behind.</summary>
    Gear,

    /// <summary>Resistances are low.</summary>
    Resistance,

    /// <summary>Move on to the next stage of the guide.</summary>
    Stage,

    /// <summary>The character level is far away from the level of the area.</summary>
    AreaLevel,

    /// <summary>Something else that is good to know.</summary>
    Tip,

    /// <summary>Passives or weapons are in the wrong weapon set.</summary>
    WrongSet,

    /// <summary>Bind skills to their weapon set.</summary>
    SkillSets,

    /// <summary>Put runes into an item.</summary>
    Runes,

    /// <summary>Anoint an amulet.</summary>
    Anoint,
}
