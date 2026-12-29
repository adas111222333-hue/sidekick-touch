using Sidekick.Builds.Guides;
using Sidekick.Builds.Models;

namespace Sidekick.Builds.Tests;

/// <summary>
/// The endgame of two guides as the app keeps them, without their texts.
/// </summary>
internal static class PlannedGuides
{
    /// <summary>A dagger Shadow, who throws with weapon set 1 and stabs with weapon set 2.</summary>
    public static BuildStage Daggers { get; } = new()
    {
        Name = "Daggers",
        Skills =
        [
            Skill("Whirling Blades", GemKind.Active, WeaponSets.Set1, ["Ricochet II", "Fork", "Brutality II", "Inner Rage"]),
            Skill("Viper Strike", GemKind.Active, WeaponSets.Set2, ["Deadly Poison II", "Escalating Poison", "Excision", "Swift Affliction II"]),
            Skill("Blade Vortex", GemKind.Active, WeaponSets.Set1, ["Brutality II", "Burgeon I", "Durability II", "Heft"]),
            Skill("Shroud", GemKind.Active, WeaponSets.None, ["Conceal", "Second Wind III", "Beguiling Shades", "Cooldown Recovery II"]),
            Skill("Grim Bargain", GemKind.Spirit, WeaponSets.None, ["Clarity I"]),
            Skill("Herald of Blood", GemKind.Spirit, WeaponSets.None, ["Magnified Area II", "Stun II", "Culling Strike II", "Physical Mastery"]),
        ],
        Passives =
        [
            .. Passives(0, [10364, 55342, 17248, 52980, 18970, 44343, 53960, 30555, 49220, 21336, 62984, 11938, 4203, 59603, 4157, 49046, 55276, 8569, 42857, 20024, 17366, 47177, 8975, 34168, 7405, 4850, 7576, 55507, 42736, 8540, 39964, 58182, 29361, 42064, 61196, 7344, 42076, 22359, 55088, 36778, 38338, 39987, 15975, 32545, 17706, 48198, 14725, 56045, 60685, 34233, 2254, 43736, 60692, 12925, 14666, 29695, 13411, 34136, 46034, 36479, 45230, 15408, 29479, 26931, 56176, 44223, 47307, 35503, 62159, 5257, 41029, 22219, 33104, 33866, 62841, 13769, 30346, 47614, 59636, 57110, 25827, 9485, 36302, 55241, 40068, 10552, 13748, 44239, 31517, 25557, 32683, 55668, 1826, 31950, 3688, 22290, 52260, 58329, 44563, 39037]),
            .. Passives(1, [35896, 53149, 18913, 18895, 24825, 703, 24165, 24647, 50469, 59053, 41437, 44871, 55901, 29502, 64340, 517, 48821, 56987, 11672, 57424]),
            .. Passives(2, [60083, 53941, 38614, 11722, 62431, 59651, 41654, 41033, 53149, 34006, 24825, 65437, 4059, 50336, 21080, 52351, 517, 56216, 3242, 24165]),
        ],
        AscendancyPassives = Passives(0, [1894, 27091, 13317, 15622, 4991, 1226]),
        Gear =
        [
            new StageItem { Slot = GearSlot.Weapon1, BaseType = "Cinquedea" },
            new StageItem { Slot = GearSlot.Offhand1, BaseType = "Midnight Dirk" },
            new StageItem { Slot = GearSlot.Weapon2, BaseType = "Cinquedea" },
            new StageItem { Slot = GearSlot.Offhand2, BaseType = "Cinquedea" },
            new StageItem { Slot = GearSlot.Helmet, BaseType = "Jade Tiara" },
            new StageItem { Slot = GearSlot.BodyArmour, BaseType = "Reckoner Jacket" },
            new StageItem { Slot = GearSlot.Boots, BaseType = "Daggerfoot Shoes" },
            new StageItem { Slot = GearSlot.Ring1, BaseType = "Amethyst Ring" },
            new StageItem { Slot = GearSlot.Ring2, BaseType = "Prismatic Ring" },
        ],
    };

    /// <summary>A bow Ranger. Most of the guide is without supports.</summary>
    public static BuildStage Bow { get; } = new()
    {
        Name = "Bow",
        Skills =
        [
            Skill("Tornado Shot", GemKind.Active, WeaponSets.Set1, ["Rapid Attacks II", "Pierce II", "Rapid Attacks I"]),
            Skill("Lightning Arrow", GemKind.Active, WeaponSets.Set1, []),
            Skill("Shockburst Shards", GemKind.Active, WeaponSets.Set2, []),
            Skill("Herald of Thunder", GemKind.Spirit, WeaponSets.None, []),
            Skill("Wind Dancer", GemKind.Spirit, WeaponSets.None, []),
        ],
        Passives =
        [
            .. Passives(0, [56651, 35234, 35660, 18548, 28992, 43923, 19104, 29582, 35987, 22795, 42781, 29843, 20831, 48401, 10909, 16489, 28556, 59881, 44605, 33053, 17726, 11826, 38779, 44836, 47150, 56910, 4844, 58013, 50795, 61312, 21280, 28050, 53539, 46705, 12822, 8092, 59028, 41210, 16460, 24825, 29479, 34136, 13411, 48198, 15975, 62984, 50469, 32701, 29517, 18818, 21314, 50912, 13379, 27761, 21336, 49220, 36778, 36479, 26598, 37695, 38044, 30456, 28510, 10247, 28370, 7628, 26520, 37190, 35855]),
            .. Passives(1, [36170, 53853, 45969, 28693, 49280]),
            .. Passives(2, [5702, 24647, 56045, 11604, 17367, 12761, 12249, 19156]),
        ],
        AscendancyPassives = Passives(0, [3987, 30, 39723, 5817, 61461, 42416, 46854, 12033]),
        Gear =
        [
            new StageItem { Slot = GearSlot.Weapon1, BaseType = "Dualstring Bow" },
            new StageItem { Slot = GearSlot.Offhand1, BaseType = "Broadhead Quiver" },
            new StageItem { Slot = GearSlot.Weapon2, BaseType = "Tense Crossbow" },
            new StageItem { Slot = GearSlot.BodyArmour, BaseType = "Leather Vest" },
            new StageItem { Slot = GearSlot.Gloves, BaseType = "Suede Bracers" },
            new StageItem { Slot = GearSlot.Boots, BaseType = "Rawhide Boots" },
            new StageItem { Slot = GearSlot.Amulet, BaseType = "Jade Amulet" },
            new StageItem { Slot = GearSlot.Ring1, BaseType = "Ruby Ring" },
            new StageItem { Slot = GearSlot.Ring2, BaseType = "Sapphire Ring" },
            new StageItem { Slot = GearSlot.Belt, BaseType = "Rawhide Belt" },
        ],
    };

    private static StageSkill Skill(string name, GemKind kind, WeaponSets sets, string[] supports) => new()
    {
        Name = name,
        GemId = Fakes.GameData.FindGem(name)?.Id,
        Kind = kind,
        WeaponSets = sets,
        Supports = supports.Select(x => new StageSupport { Name = x, GemId = Fakes.GameData.FindGem(x)?.Id }).ToList(),
    };

    private static List<StagePassive> Passives(int weaponSet, int[] ids) => ids.Select(x => new StagePassive { NodeId = x, WeaponSet = weaponSet }).ToList();
}
