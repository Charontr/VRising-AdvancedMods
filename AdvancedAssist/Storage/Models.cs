using System.Collections.Generic;

namespace AdvancedAssist.Storage;

// EVENT_ENVELOPE
public sealed class TelemetryEvent
{
    public long Sequence { get; set; }
    public string TimestampUtc { get; set; } = string.Empty;
    public string TimestampLocal { get; set; } = string.Empty;
    public double ServerTime { get; set; }
    public string World { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string SuggestedBranch { get; set; } = string.Empty;
    public ActorSnapshot? Actor { get; set; }
    public SourceChainSnapshot? Source { get; set; }
    public TargetSnapshot? Target { get; set; }
    public DamageDetails? Damage { get; set; }
    public List<YieldDeltaItem>? ResourceYields { get; set; }
    public InventoryDetails? Inventory { get; set; }
    public AbilityCastDetails? AbilityCast { get; set; }
    public EquipmentDetails? EquipmentChange { get; set; }
    public Dictionary<string, object?>? Extra { get; set; }
}

// VECTOR
public readonly struct Float3Record
{
    public float X { get; init; }
    public float Y { get; init; }
    public float Z { get; init; }
}

// ACTOR
public sealed class ActorSnapshot
{
    public string EntityId { get; set; } = string.Empty;
    public string UserEntityId { get; set; } = string.Empty;
    public string CharacterName { get; set; } = string.Empty;
    public ulong PlatformId { get; set; }
    public bool IsPlayer { get; set; }
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public Float3Record? Position { get; set; }
    public int EquippedWeaponGuid { get; set; }
    public string EquippedWeaponName { get; set; } = string.Empty;
    public string DetectedToolKind { get; set; } = string.Empty;
    public int EquippedGrimoireGuid { get; set; }
    public string EquippedGrimoireName { get; set; } = string.Empty;
    public float WeaponLevel { get; set; }
    public float ArmorLevel { get; set; }
    public float SpellLevel { get; set; }
    public float FullGearLevel { get; set; }
    public int LastCastAbilityGuid { get; set; }
    public string LastCastAbilityName { get; set; } = string.Empty;
    public int LastCastGroupGuid { get; set; }
    public string LastCastGroupName { get; set; } = string.Empty;
}

// SOURCE_CHAIN
public sealed class SourceChainSnapshot
{
    public string DirectEntityId { get; set; } = string.Empty;
    public int DirectPrefabGuid { get; set; }
    public string DirectPrefabName { get; set; } = string.Empty;
    public string DirectCategory { get; set; } = string.Empty;
    public int AbilityGuid { get; set; }
    public string AbilityName { get; set; } = string.Empty;
    public int AbilityGroupGuid { get; set; }
    public string AbilityGroupName { get; set; } = string.Empty;
    public string AttackCategory { get; set; } = string.Empty;
    public bool KilledByFollower { get; set; }
    public string? FollowerEntityId { get; set; }
    public int? FollowerPrefabGuid { get; set; }
    public string? FollowerPrefabName { get; set; }
    public List<string> Chain { get; set; } = new();
}

// TARGET
public sealed class TargetSnapshot
{
    public string EntityId { get; set; } = string.Empty;
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string? LocalizedName { get; set; }
    public Float3Record? Position { get; set; }
    public string MainCategory { get; set; } = string.Empty;
    public string MaterialCategory { get; set; } = string.Empty;
    public string UnitCategory { get; set; } = string.Empty;
    public string StructureCategory { get; set; } = string.Empty;
    public int ResourceLevel { get; set; }
    public int UnitLevel { get; set; }
    public bool? IsVBlood { get; set; }
    public bool? IsSummonOrMinion { get; set; }
    public bool? HasFollowerComponent { get; set; }
    public string? FactionName { get; set; }
    public float? PhysicalPower { get; set; }
    public float? SpellPower { get; set; }
    public float? PassiveHealthRegen { get; set; }
    public float? MoveSpeed { get; set; }
    public int? TeamValue { get; set; }
    public int? TeamFactionIndex { get; set; }
    public float? HealthBefore { get; set; }
    public float? HealthAfter { get; set; }
    public float? MaxHealth { get; set; }
    public bool? IsDeadAfter { get; set; }
    public string? BloodTypeName { get; set; }
    public float? BloodQuality { get; set; }
    public List<YieldBufferItem>? YieldPool { get; set; }
    public List<DropTableEntry>? DropTables { get; set; }
    public List<string>? Components { get; set; }
}

// DAMAGE_AND_YIELDS
public sealed class DamageDetails
{
    public string StatType { get; set; } = string.Empty;
    public float Change { get; set; }
    public float OriginalChange { get; set; }
    public float ActualHealthDelta { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Flags { get; set; } = string.Empty;
    public string? MainDamageType { get; set; }
    public float? MainFactor { get; set; }
    public float? ResourceModifier { get; set; }
    public float? RawDamage { get; set; }
    public float? Modifier { get; set; }
    public float? WoodModifier { get; set; }
    public float? MineralModifier { get; set; }
    public float? VegetationModifier { get; set; }
    public bool KilledOnThisHit { get; set; }
}

public sealed class YieldBufferItem
{
    public int ItemGuid { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int TotalAmount { get; set; }
    public int AmountTaken { get; set; }
    public int RemainingAmount { get; set; }
}

public sealed class YieldDeltaItem
{
    public int ItemGuid { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int DeltaYielded { get; set; }
    public int AmountTakenAfter { get; set; }
    public int TotalNodeCapacity { get; set; }
    public string TriggerStage { get; set; } = string.Empty;
}

public sealed class DropTableEntry
{
    public int DropTableGuid { get; set; }
    public string DropTableName { get; set; } = string.Empty;
    public string Trigger { get; set; } = string.Empty;
}

// INVENTORY_ABILITY_EQUIPMENT
public sealed class InventoryDetails
{
    public string ChangeType { get; set; } = string.Empty;
    public int ItemGuid { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int Amount { get; set; }
    public string InventoryEntityId { get; set; } = string.Empty;
    public string? CorrelatedAction { get; set; }
    public int? CorrelatedTargetGuid { get; set; }
    public string? CorrelatedTargetName { get; set; }
}

public sealed class AbilityCastDetails
{
    public int AbilityGuid { get; set; }
    public string AbilityName { get; set; } = string.Empty;
    public int AbilityGroupGuid { get; set; }
    public string AbilityGroupName { get; set; } = string.Empty;
    public string WeaponAtCastName { get; set; } = string.Empty;
    public int WeaponAtCastGuid { get; set; }
}

public sealed class EquipmentDetails
{
    public string Action { get; set; } = string.Empty;
    public int WeaponGuid { get; set; }
    public string WeaponName { get; set; } = string.Empty;
    public string ToolKind { get; set; } = string.Empty;
    public int GrimoireGuid { get; set; }
    public string GrimoireName { get; set; } = string.Empty;
    public float WeaponLevel { get; set; }
    public float ArmorLevel { get; set; }
    public float SpellLevel { get; set; }
}
