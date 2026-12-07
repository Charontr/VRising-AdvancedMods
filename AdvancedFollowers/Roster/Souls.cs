using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;

namespace AdvancedFollowers.Roster;

// ENUMS
public enum SpiritStatKind
{
    AttackDamage = 0,
    CritPower = 1,
    AttackSpeed = 2,
    LifeSteal = 3,
    MaxHealth = 4
}

public enum CombatStance
{
    Aggressive = 0,
    Defensive = 1,
    Passive = 2
}

public enum SpiritArchetype
{
    Beast = 0,
    Undead = 1,
    Human = 2,
    Demon = 3,
    Mechanical = 4,
    VBlood = 5
}

public enum SpiritEquipSlot
{
    Headgear = 0,
    Chest = 1,
    Legs = 2,
    Footgear = 3,
    Cloak = 4,
    Gloves = 5,
    Weapon = 6,
    MagicSource = 7
}

public enum GearArchetype
{
    Standard = 0,
    Warrior = 1,
    Rogue = 2,
    Brute = 3,
    Scholar = 4
}

[Flags]
public enum SpiritGearEffects
{
    None = 0,
    CleaveStrike = 1 << 0,
    RendBleed = 1 << 1,
    CrushingImpact = 1 << 2,
    ArmorPiercer = 1 << 3,
    ShadowTempo = 1 << 4,
    SoulReap = 1 << 5,
    LongshotPrecision = 1 << 6,
    BulwarkPlate = 1 << 7,
    AgileStep = 1 << 8,
    ArcaneResonance = 1 << 9,
    ShroudWard = 1 << 10,
    RogueInstinct = 1 << 11,
    BruteSiphon = 1 << 12,
    ScholarFocus = 1 << 13,
    CrownCommand = 1 << 14
}

// PERSISTED_MODELS
public sealed class SpellModEntryRecord
{
    public int Id { get; set; }
    public float Power { get; set; }
}

public sealed class EquippedItemRecord
{
    public SpiritEquipSlot Slot { get; set; }
    public int PrefabGuid { get; set; }
    public float Durability { get; set; } = -1f;
    public float MaxDurability { get; set; } = -1f;
    public bool IsLegendary { get; set; }
    public byte LegendaryTier { get; set; }
    public List<SpellModEntryRecord> StatMods { get; set; } = new();
    public List<SpellModEntryRecord> AbilityMods0 { get; set; } = new();
    public List<SpellModEntryRecord> AbilityMods1 { get; set; } = new();
    public List<SpellModEntryRecord> SpellMods { get; set; } = new();
}

public sealed class StatRollRecord
{
    public int StatIndex { get; set; }
    public double Delta { get; set; }
}

public sealed class SpiritRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string CustomName { get; set; } = string.Empty;
    public SpiritArchetype Archetype { get; set; }
    public bool IsVBlood { get; set; }
    public bool IsShiny { get; set; }
    public bool IsLocked { get; set; }
    public int CapturedMobLevel { get; set; } = 1;

    public int Level { get; set; } = 1;
    public double CurrentXp { get; set; }
    public double TotalEarnedXp { get; set; }
    public int PrestigeStars { get; set; }

    public double AttackBonus { get; set; } = 1.0;
    public double CritBonus { get; set; } = 1.0;
    public double SpeedBonus { get; set; } = 1.0;
    public double LeechBonus { get; set; } = 0.5;
    public double HealthBonus { get; set; } = 2.0;

    public List<StatRollRecord> RollHistory { get; set; } = new();
    public List<int> BlessingIds { get; set; } = new();
    public List<EquippedItemRecord> Equipment { get; set; } = new();
    public long ReviveAvailableUnixMs { get; set; }
    public SpiritDutyKind Duty { get; set; }
    public long DutyStartedUnixMs { get; set; }
    public int PendingDutyBags { get; set; }
    public CargoState Cargo { get; set; } = new();

    public string DisplayName => !string.IsNullOrWhiteSpace(CustomName) ? CustomName : OriginalName;

    public int GetRemainingCooldownSeconds(long nowUnixMs)
        => ReviveAvailableUnixMs <= nowUnixMs ? 0 : (int)Math.Ceiling((ReviveAvailableUnixMs - nowUnixMs) / 1000.0);

    public void AddStatDelta(int statIndex, double delta)
    {
        switch ((SpiritStatKind)Math.Clamp(statIndex, 0, 4))
        {
            case SpiritStatKind.AttackDamage:
                AttackBonus = Math.Max(0.2, Math.Round(AttackBonus + delta, 2));
                break;
            case SpiritStatKind.CritPower:
                CritBonus = Math.Max(0.2, Math.Round(CritBonus + delta, 2));
                break;
            case SpiritStatKind.AttackSpeed:
                SpeedBonus = Math.Max(0.2, Math.Round(SpeedBonus + delta, 2));
                break;
            case SpiritStatKind.LifeSteal:
                LeechBonus = Math.Max(0.1, Math.Round(LeechBonus + delta, 2));
                break;
            case SpiritStatKind.MaxHealth:
                HealthBonus = Math.Max(0.5, Math.Round(HealthBonus + delta, 2));
                break;
        }
    }

    public static string GetStatName(int statIndex)
    {
        return (SpiritStatKind)Math.Clamp(statIndex, 0, 4) switch
        {
            SpiritStatKind.AttackDamage => Phrases.StatAttack,
            SpiritStatKind.CritPower => Phrases.StatCrit,
            SpiritStatKind.AttackSpeed => Phrases.StatSpeed,
            SpiritStatKind.LifeSteal => Phrases.StatLeech,
            _ => Phrases.StatHealth
        };
    }

    public static string GetArchetypeLabel(SpiritArchetype arch)
    {
        return arch switch
        {
            SpiritArchetype.Beast => Phrases.ArchBeast,
            SpiritArchetype.Undead => Phrases.ArchUndead,
            SpiritArchetype.Human => Phrases.ArchHuman,
            SpiritArchetype.Demon => Phrases.ArchDemon,
            SpiritArchetype.Mechanical => Phrases.ArchMechanical,
            SpiritArchetype.VBlood => Phrases.ArchVBlood,
            _ => Phrases.ArchSpirit
        };
    }

    public static string GetStanceLabel(CombatStance stance)
    {
        return stance switch
        {
            CombatStance.Defensive => Phrases.StanceDefensive,
            CombatStance.Passive => Phrases.StancePassive,
            _ => Phrases.StanceAggressive
        };
    }

    public static string GetStanceShort(CombatStance stance)
    {
        return stance switch
        {
            CombatStance.Defensive => Phrases.StanceShortDef,
            CombatStance.Passive => Phrases.StanceShortPas,
            _ => Phrases.StanceShortAgg
        };
    }

    public static string GetStanceDescription(CombatStance stance)
    {
        return stance switch
        {
            CombatStance.Defensive => Phrases.StanceDescDefensive,
            CombatStance.Passive => Phrases.StanceDescPassive,
            _ => Phrases.StanceDescAggressive
        };
    }

    public static string GetEquipSlotLabel(SpiritEquipSlot slot)
    {
        return slot switch
        {
            SpiritEquipSlot.Headgear => Phrases.SlotHeadgear,
            SpiritEquipSlot.Chest => Phrases.SlotChest,
            SpiritEquipSlot.Legs => Phrases.SlotLegs,
            SpiritEquipSlot.Footgear => Phrases.SlotFootgear,
            SpiritEquipSlot.Cloak => Phrases.SlotCloak,
            SpiritEquipSlot.Gloves => Phrases.SlotGloves,
            SpiritEquipSlot.Weapon => Phrases.SlotWeapon,
            _ => Phrases.SlotMagicSource
        };
    }

    public static string GetEquipSlotShortTag(SpiritEquipSlot slot)
    {
        return slot switch
        {
            SpiritEquipSlot.Headgear => Phrases.TagHeadgear,
            SpiritEquipSlot.Chest => Phrases.TagChest,
            SpiritEquipSlot.Legs => Phrases.TagLegs,
            SpiritEquipSlot.Footgear => Phrases.TagFootgear,
            SpiritEquipSlot.Cloak => Phrases.TagCloak,
            SpiritEquipSlot.Gloves => Phrases.TagGloves,
            SpiritEquipSlot.Weapon => Phrases.TagWeapon,
            _ => Phrases.TagMagicSource
        };
    }
}

public sealed class PlayerSoulProfile
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int SelectedSlotIndex { get; set; }
    public int ActiveSlotIndex { get; set; } = -1;
    public CombatStance Stance { get; set; } = CombatStance.Aggressive;
    public long SummonCooldownUntilUnixMs { get; set; }
    public int AncientShards { get; set; }
    public SpiritCaptureSettings? CaptureFilter { get; set; }
    public List<SpiritRecord> Pool { get; set; } = new();

    public int GetRemainingSummonCooldownSeconds(long nowUnixMs)
        => SummonCooldownUntilUnixMs <= nowUnixMs ? 0 : (int)Math.Ceiling((SummonCooldownUntilUnixMs - nowUnixMs) / 1000.0);
}

public sealed class ProfilesDatabase
{
    public string SavedAtLocal { get; set; } = string.Empty;
    public List<PlayerSoulProfile> Profiles { get; set; } = new();
}

// LIVE_HUD_SNAPSHOT_MODELS
public sealed class HudBlessingView
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
}

public sealed class HudSpiritView
{
    public int SlotNumber { get; set; }
    public string Id { get; set; } = string.Empty;
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string OriginalName { get; set; } = string.Empty;
    public string ArchetypeName { get; set; } = string.Empty;
    public SpiritArchetype Archetype { get; set; }
    public bool IsVBlood { get; set; }
    public bool IsShiny { get; set; }
    public bool IsLocked { get; set; }
    public bool IsActive { get; set; }
    public bool IsPhasedBat { get; set; }

    public int Level { get; set; }
    public double CurrentXp { get; set; }
    public double RequiredXp { get; set; }
    public double TotalEarnedXp { get; set; }
    public double FusionGrantPreviewXp { get; set; }
    public int PrestigeStars { get; set; }

    public float CurrentHp { get; set; }
    public float MaxHp { get; set; }
    public long ReviveAvailableUnixMs { get; set; }

    public double AttackBonus { get; set; }
    public double CritBonus { get; set; }
    public double SpeedBonus { get; set; }
    public double LeechBonus { get; set; }
    public double HealthBonus { get; set; }
    public SpiritDutyKind Duty { get; set; }
    public string DutyLabel { get; set; } = string.Empty;
    public string DutyShortTag { get; set; } = string.Empty;
    public int DutyProgressPct { get; set; }
    public int PendingDutyBags { get; set; }
    public float CastleSpeedBonusPct { get; set; }

    public List<HudBagItemView> CargoItems { get; set; } = new();
    public List<HudBlessingView> Blessings { get; set; } = new();
    public HudGearSummaryView Gear { get; set; } = new();
    public List<HudEquippedItemView> Equipment { get; set; } = new();
}

public sealed class HudGearSummaryView
{
    public int EquippedCount { get; set; }
    public float TotalGearLevel { get; set; }
    public float EffectPotency { get; set; }
    public float AttackPercent { get; set; }
    public float FlatPower { get; set; }
    public float DefensePercent { get; set; }
    public float FlatHealth { get; set; }
    public float HealthPercent { get; set; }
    public float CritChancePercent { get; set; }
    public float CritDamagePercent { get; set; }
    public float AttackSpeedPercent { get; set; }
    public float LifeLeechPercent { get; set; }
    public float MoveSpeedPercent { get; set; }
    public string ActiveSetName { get; set; } = string.Empty;
    public int ActiveSetCount { get; set; }
    public SpiritGearEffects EffectFlags { get; set; }
    public string EffectsSummary { get; set; } = string.Empty;
}

public sealed class HudEquippedItemView
{
    public SpiritEquipSlot Slot { get; set; }
    public int PrefabGuid { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public float GearLevel { get; set; }
    public int DurabilityPercent { get; set; } = 100;
    public bool IsLegendary { get; set; }
    public string StatSummary { get; set; } = string.Empty;
}

public sealed class HudBagItemView
{
    public bool IsCargo { get; set; }
    public bool IsCargoPending { get; set; }
    public string CargoPrefab { get; set; } = string.Empty;
    public int CargoAmount { get; set; }
    public int BagSlotIndex { get; set; }
    public int PrefabGuid { get; set; }
    public SpiritEquipSlot TargetSlot { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public float GearLevel { get; set; }
    public int DurabilityPercent { get; set; } = 100;
    public bool IsBroken { get; set; }
    public bool IsLegendary { get; set; }
    public string StatSummary { get; set; } = string.Empty;
}

public sealed class HudSynergyView
{
    public string Name { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
}

public sealed class HudSnapshotDocument
{
    public string Language { get; set; } = "tr";
    public long Sequence { get; set; }
    public long UpdatedUnixMs { get; set; }
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int MaxPoolSize { get; set; } = 5;
    public int MaxSpiritLevel { get; set; } = 100;
    public int PrestigeMinLevel { get; set; } = 50;
    public int SelectedSlotIndex { get; set; }
    public int ActiveSlotIndex { get; set; } = -1;
    public long SummonCooldownUntilUnixMs { get; set; }
    public int AncientShards { get; set; }
    public float TotalCastleSpeedBonusPct { get; set; }
    public CombatStance Stance { get; set; }
    public string FocusTargetName { get; set; } = string.Empty;
    public SpiritCaptureSettings CaptureFilter { get; set; } = new();
    public List<HudSpiritView> Spirits { get; set; } = new();
    public List<HudSynergyView> Synergies { get; set; } = new();
    public List<HudBagItemView> BagItems { get; set; } = new();
}
