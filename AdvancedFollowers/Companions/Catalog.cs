using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using Il2CppInterop.Runtime;
using ProjectM;
using Stunlock.Core;
using Stunlock.Localization;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public sealed class ItemStatProfile
{
    public int PrefabGuid { get; init; }
    public string PrefabName { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool IsEquippable { get; init; }
    public bool IsShattered { get; init; }
    public SpiritEquipSlot Slot { get; init; }
    public WeaponType WeaponKind { get; init; }
    public GearArchetype Archetype { get; init; }
    public int SetGuid { get; init; }
    public string SetName { get; init; } = string.Empty;
    public float GearLevel { get; init; }
    public float TierFactor { get; init; }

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
    public SpiritGearEffects EffectFlag { get; init; }
}

public static class Catalog
{
    // CACHES
    private static readonly ConcurrentDictionary<int, ItemStatProfile> ItemCache = new();
    private static PrefabCollectionSystem? _cachedPrefabSys;

    public static (HudGearSummaryView Summary, List<HudEquippedItemView> EquippedViews) ComputeSpiritGear(
        EntityManager em,
        World world,
        SpiritRecord spirit) => Outfitter.ComputeSpiritGear(em, world, spirit);

    public static string FormatItemStatSummary(ItemStatProfile p, bool isLegendary = false, float extraAtk = 0f)
        => Outfitter.FormatItemStatSummary(p, isLegendary, extraAtk);

    // SLOT_MAPPING
    public static bool TryMapEquipSlot(EquipmentType eqType, out SpiritEquipSlot slot)
    {
        switch (eqType)
        {
            case EquipmentType.Headgear: slot = SpiritEquipSlot.Headgear; return true;
            case EquipmentType.Chest: slot = SpiritEquipSlot.Chest; return true;
            case EquipmentType.Legs: slot = SpiritEquipSlot.Legs; return true;
            case EquipmentType.Footgear: slot = SpiritEquipSlot.Footgear; return true;
            case EquipmentType.Cloak: slot = SpiritEquipSlot.Cloak; return true;
            case EquipmentType.Gloves: slot = SpiritEquipSlot.Gloves; return true;
            case EquipmentType.Weapon: slot = SpiritEquipSlot.Weapon; return true;
            case EquipmentType.MagicSource: slot = SpiritEquipSlot.MagicSource; return true;
            default: slot = default; return false;
        }
    }

    // PREFAB_INSPECTION
    public static bool TryInspectItem(EntityManager em, World world, PrefabGUID itemGuid, out ItemStatProfile profile)
    {
        int hash = itemGuid._Value;
        if (hash == 0)
        {
            profile = new ItemStatProfile();
            return false;
        }

        if (ItemCache.TryGetValue(hash, out var cached))
        {
            profile = cached;
            return cached.IsEquippable;
        }

        profile = BuildItemProfile(em, world, itemGuid);
        ItemCache[hash] = profile;
        return profile.IsEquippable;
    }

    private static ItemStatProfile BuildItemProfile(EntityManager em, World world, PrefabGUID itemGuid)
    {
        Entity prefabEntity = ResolvePrefabEntity(world, itemGuid);
        string prefabName = Bridge.ResolvePrefabName(itemGuid, world);
        if (prefabEntity == Entity.Null || !Bridge.TryRead<EquippableData>(em, prefabEntity, out var eqData))
            return new ItemStatProfile { PrefabGuid = itemGuid._Value, PrefabName = prefabName, IsEquippable = false };

        if (!TryMapEquipSlot(eqData.EquipmentType, out var slot))
            return new ItemStatProfile { PrefabGuid = itemGuid._Value, PrefabName = prefabName, IsEquippable = false };

        bool shattered = Bridge.Has<ShatteredItem>(em, prefabEntity);
        Entity buffEntity = eqData.BuffGuid._Value != 0 ? ResolvePrefabEntity(world, eqData.BuffGuid) : Entity.Null;

        float gearLv = ReadGearLevel(em, prefabEntity, buffEntity, prefabName, slot);
        float tierFactor = Arsenal.ComputeSlotTierFactor(slot, gearLv);
        string displayName = ResolveItemDisplayName(world, itemGuid, prefabName, slot);
        string setPrefabName = eqData.EquipmentSet._Value != 0 ? Bridge.ResolvePrefabName(eqData.EquipmentSet, world) : string.Empty;
        string setName = !string.IsNullOrWhiteSpace(setPrefabName) ? Nomenclature.HumanizeSetName(setPrefabName) : string.Empty;
        GearArchetype archetype = ClassifyGearArchetype(em, prefabEntity, buffEntity, prefabName, setPrefabName);

        var res = new ItemStatProfile
        {
            PrefabGuid = itemGuid._Value,
            PrefabName = prefabName,
            DisplayName = displayName,
            IsEquippable = true,
            IsShattered = shattered,
            Slot = slot,
            WeaponKind = eqData.WeaponType,
            Archetype = archetype,
            SetGuid = eqData.EquipmentSet._Value,
            SetName = setName,
            GearLevel = MathF.Round(gearLv, 1),
            TierFactor = tierFactor,
            EffectFlag = Arsenal.ResolveItemEffect(slot, eqData.WeaponType, archetype)
        };

        Arsenal.ApplyArchetypeSlotProfile(res);
        RoundProfileStats(res);
        return res;
    }

    internal static GearArchetype ClassifyGearArchetype(
        EntityManager em,
        Entity itemPrefab,
        Entity buffPrefab,
        string prefabName,
        string setPrefabName)
    {
        string combined = $"{prefabName} {setPrefabName}".ToUpperInvariant();
        if (combined.Contains("ROGUE") || combined.Contains("SHADOW") || combined.Contains("ASSASSIN") ||
            combined.Contains("HUNTER") || combined.Contains("STALKER") || combined.Contains("PHANTOM") ||
            combined.Contains("EMERALD") || combined.Contains("TOPAZ"))
        {
            return GearArchetype.Rogue;
        }

        if (combined.Contains("BRUTE") || combined.Contains("GRIM") || combined.Contains("CRIMSON") ||
            combined.Contains("BLOOD") || combined.Contains("RUBY") || combined.Contains("GARNET"))
        {
            return GearArchetype.Brute;
        }

        if (combined.Contains("SCHOLAR") || combined.Contains("MALEFICER") || combined.Contains("MAGE") ||
            combined.Contains("DAWN") || combined.Contains("SAPPHIRE") || combined.Contains("AMETHYST") ||
            combined.Contains("MIST") || combined.Contains("CORRUPTED"))
        {
            return GearArchetype.Scholar;
        }

        if (combined.Contains("WARRIOR") || combined.Contains("DREAD") || combined.Contains("KNIGHT") ||
            combined.Contains("TEMPLAR") || combined.Contains("IMMORTAL") || combined.Contains("DIAMOND"))
        {
            return GearArchetype.Warrior;
        }

        float critWeight = 0f, hasteWeight = 0f, spellWeight = 0f, physWeight = 0f;
        AccumulateArchetypeHints(em, itemPrefab, ref critWeight, ref hasteWeight, ref spellWeight, ref physWeight);
        if (buffPrefab != Entity.Null)
            AccumulateArchetypeHints(em, buffPrefab, ref critWeight, ref hasteWeight, ref spellWeight, ref physWeight);

        if (critWeight > 0.01f && critWeight >= hasteWeight && critWeight >= spellWeight)
            return GearArchetype.Rogue;
        if (spellWeight > 0.01f && spellWeight >= physWeight)
            return GearArchetype.Scholar;
        if (hasteWeight > 0.01f)
            return GearArchetype.Brute;
        if (physWeight > 0.01f)
            return GearArchetype.Warrior;

        return GearArchetype.Standard;
    }

    private static void AccumulateArchetypeHints(
        EntityManager em,
        Entity entity,
        ref float crit,
        ref float haste,
        ref float spell,
        ref float phys)
    {
        try
        {
            if (!Bridge.Exists(em, entity) || !Bridge.Has<ModifyUnitStatBuff_DOTS>(em, entity))
                return;

            var buf = em.GetBuffer<ModifyUnitStatBuff_DOTS>(entity);
            for (int i = 0; i < buf.Length; i++)
            {
                var st = buf[i].StatType;
                if (st is UnitStatType.PhysicalCriticalStrikeChance or UnitStatType.MovementSpeed or UnitStatType.BonusMovementSpeed)
                    crit += 1f;
                else if (st is UnitStatType.PrimaryAttackSpeed or UnitStatType.PrimaryLifeLeech or UnitStatType.PhysicalLifeLeech)
                    haste += 1f;
                else if (st is UnitStatType.SpellPower or UnitStatType.BonusSpellPower or UnitStatType.SpellCooldownRecoveryRate or UnitStatType.SpellCriticalStrikeChance)
                    spell += 1f;
                else if (st is UnitStatType.PhysicalPower or UnitStatType.BonusPhysicalPower or UnitStatType.WeaponCooldownRecoveryRate or UnitStatType.DamageReduction)
                    phys += 1f;
            }
        }
        catch
        {
        }
    }

    private static float ReadGearLevel(EntityManager em, Entity itemPrefab, Entity buffPrefab, string prefabName, SpiritEquipSlot slot)
    {
        float lv = 0f;
        Entity[] check = { itemPrefab, buffPrefab };
        for (int i = 0; i < check.Length; i++)
        {
            Entity e = check[i];
            if (e == Entity.Null)
                continue;

            if (Bridge.TryRead<WeaponLevelSource>(em, e, out var wl) && wl.Level > lv) lv = wl.Level;
            if (Bridge.TryRead<ArmorLevelSource>(em, e, out var al) && al.Level > lv) lv = al.Level;
            if (Bridge.TryRead<SpellLevelSource>(em, e, out var sl) && sl.Level > lv) lv = sl.Level;
            if (Bridge.TryRead<MiscItemLevelSource>(em, e, out var ml) && ml.Level > lv) lv = ml.Level;
        }

        if (lv > 0.1f)
            return lv;

        string u = (prefabName ?? string.Empty).ToUpperInvariant();
        for (int t = 9; t >= 1; t--)
        {
            if (u.Contains($"T0{t}"))
                return slot is SpiritEquipSlot.Weapon or SpiritEquipSlot.MagicSource ? t * 3f : t * 1.0f;
        }

        if (u.Contains("DRACULA") || u.Contains("IMMORTAL") || u.Contains("LEGENDARY"))
            return slot == SpiritEquipSlot.Weapon ? 30f : 9f;
        if (u.Contains("SANGUINE") || u.Contains("DAWNTHORN") || u.Contains("SHADOWMOON"))
            return slot == SpiritEquipSlot.Weapon ? 24f : 7f;

        return slot is SpiritEquipSlot.Cloak or SpiritEquipSlot.Headgear ? 3f : 2f;
    }

    private static void RoundProfileStats(ItemStatProfile p)
    {
        p.AttackPercent = MathF.Round(p.AttackPercent, 1);
        p.FlatPower = 0f;
        p.DefensePercent = MathF.Round(p.DefensePercent, 1);
        p.FlatHealth = 0f;
        p.HealthPercent = MathF.Round(p.HealthPercent, 1);
        p.CritChancePercent = MathF.Round(p.CritChancePercent, 1);
        p.CritDamagePercent = MathF.Round(p.CritDamagePercent, 1);
        p.AttackSpeedPercent = MathF.Round(p.AttackSpeedPercent, 1);
        p.LifeLeechPercent = MathF.Round(p.LifeLeechPercent, 1);
        p.MoveSpeedPercent = MathF.Round(p.MoveSpeedPercent, 1);
    }

    private static string ResolveItemDisplayName(World world, PrefabGUID itemGuid, string prefabName, SpiritEquipSlot slot)
    {
        string slotFallback = SpiritRecord.GetEquipSlotLabel(slot);
        string trHumanized = Nomenclature.HumanizeEquipmentName(prefabName, slotFallback);
        try
        {
            var gds = Bridge.GetGameDataSystem(world);
            if (gds != null)
            {
                var mItem = gds.ManagedDataRegistry.GetOrDefaultWithoutLogging<ManagedItemData>(itemGuid);
                if (mItem != null && !mItem.WasCollected && mItem.Pointer != IntPtr.Zero &&
                    Localization.Initialized && Localization.HasKey(mItem.Name.Key))
                {
                    string loc = Phrases.SanitizeAsciiAndTurkish(Localization.Get(mItem.Name, false));
                    if (!string.IsNullOrWhiteSpace(loc) && ContainsTurkishGlyph(loc))
                        return loc;
                }
            }
        }
        catch
        {
        }

        return trHumanized;
    }

    private static bool ContainsTurkishGlyph(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] is 'ç' or 'Ç' or 'ğ' or 'Ğ' or 'ı' or 'İ' or 'ö' or 'Ö' or 'ş' or 'Ş' or 'ü' or 'Ü')
                return true;
        }

        return false;
    }

    internal static Entity ResolvePrefabEntity(World world, PrefabGUID guid)
    {
        try
        {
            var gds = Bridge.GetGameDataSystem(world);
            if (gds != null && gds.ItemHashLookupMap.IsCreated && gds.ItemHashLookupMap.TryGetValue(guid, out var iData) && iData.Entity != Entity.Null)
                return iData.Entity;

            if (_cachedPrefabSys == null || _cachedPrefabSys.WasCollected || !_cachedPrefabSys.World.IsCreated)
                _cachedPrefabSys = world.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();

            if (_cachedPrefabSys != null && _cachedPrefabSys._PrefabLookupMap.IsCreated &&
                _cachedPrefabSys._PrefabLookupMap.GuidToEntityMap.IsCreated &&
                _cachedPrefabSys._PrefabLookupMap.GuidToEntityMap.TryGetValue(guid, out Entity ent))
            {
                return ent;
            }
        }
        catch
        {
        }

        return Entity.Null;
    }

    public static void Reset()
    {
        ItemCache.Clear();
        _cachedPrefabSys = null;
    }
}
