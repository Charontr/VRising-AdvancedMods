using System;
using System.Collections.Concurrent;
using System.Text;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using ProjectM;

namespace AdvancedFollowers.Companions;

public static partial class Arsenal
{
    // STATE
    private static readonly ConcurrentDictionary<long, double> RendedTargets = new();
    private static readonly ConcurrentDictionary<ulong, int> SpiritHitCounters = new();

    // TIER_CURVE
    public static float ComputeSlotTierFactor(SpiritEquipSlot slot, float gearLv)
    {
        float lv = MathF.Max(1f, gearLv);
        return slot switch
        {
            SpiritEquipSlot.Weapon => Math.Clamp(0.18f + ((lv - 3f) / 27f) * 0.82f, 0.20f, 1.00f),
            SpiritEquipSlot.MagicSource => Math.Clamp(0.20f + ((lv - 6f) / 21f) * 0.80f, 0.22f, 1.00f),
            SpiritEquipSlot.Cloak or SpiritEquipSlot.Headgear => Math.Clamp(0.22f + ((lv - 2f) / 7f) * 0.78f, 0.25f, 1.00f),
            _ => Math.Clamp(0.18f + ((lv - 1.5f) / 7.5f) * 0.82f, 0.20f, 1.00f)
        };
    }

    // GEAR_TYPE_PROFILES
    public static void ApplyArchetypeSlotProfile(ItemStatProfile p)
    {
        float t = Math.Clamp(p.TierFactor, 0.20f, 1.00f);
        switch (p.Slot)
        {
            case SpiritEquipSlot.Weapon:
                ApplyWeaponTypeModifiers(p, t);
                break;

            case SpiritEquipSlot.Chest:
            case SpiritEquipSlot.Legs:
            case SpiritEquipSlot.Gloves:
            case SpiritEquipSlot.Footgear:
                ApplyArmorArchetypeModifiers(p, t);
                break;

            case SpiritEquipSlot.MagicSource:
                ApplyAmuletArchetypeModifiers(p, t);
                break;

            case SpiritEquipSlot.Cloak:
                p.DefensePercent += 0.8f + t * 2.4f;
                p.MoveSpeedPercent += 1.0f + t * 2.5f;
                if (p.Archetype == GearArchetype.Brute) p.LifeLeechPercent += 0.6f + t * 1.4f;
                else if (p.Archetype == GearArchetype.Rogue) p.CritChancePercent += 0.6f + t * 1.4f;
                else p.HealthPercent += 1.0f + t * 2.4f;
                break;

            case SpiritEquipSlot.Headgear:
                p.DefensePercent += 0.6f + t * 1.8f;
                p.CritDamagePercent += 1.5f + t * 3.5f;
                p.AttackSpeedPercent += 0.6f + t * 1.6f;
                break;
        }
    }

    private static void ApplyWeaponTypeModifiers(ItemStatProfile p, float t)
    {
        switch (p.WeaponKind)
        {
            case WeaponType.Sword:
            case WeaponType.Twinblades:
                p.AttackPercent += 1.4f + t * 4.2f;
                p.AttackSpeedPercent += 1.5f + t * 3.8f;
                break;
            case WeaponType.Axes:
                p.AttackPercent += 1.2f + t * 3.6f;
                p.AttackSpeedPercent += 1.2f + t * 3.0f;
                p.LifeLeechPercent += 0.8f + t * 2.0f;
                break;
            case WeaponType.Mace:
            case WeaponType.GreatSword:
                p.AttackPercent += 1.8f + t * 5.0f;
                p.DefensePercent += 1.0f + t * 2.8f;
                break;
            case WeaponType.Spear:
            case WeaponType.Whip:
                p.AttackPercent += 1.4f + t * 4.0f;
                p.CritDamagePercent += 2.5f + t * 6.5f;
                break;
            case WeaponType.Slashers:
            case WeaponType.Daggers:
            case WeaponType.Claws:
            case WeaponType.Rapier:
                p.CritChancePercent += 1.4f + t * 3.6f;
                p.CritDamagePercent += 2.5f + t * 6.5f;
                p.MoveSpeedPercent += 1.0f + t * 2.2f;
                break;
            case WeaponType.Scythe:
                p.AttackPercent += 1.2f + t * 3.4f;
                p.CritChancePercent += 1.0f + t * 2.4f;
                p.LifeLeechPercent += 0.9f + t * 2.2f;
                break;
            default:
                p.AttackPercent += 1.4f + t * 4.0f;
                p.CritChancePercent += 1.2f + t * 3.0f;
                break;
        }
    }

    private static void ApplyArmorArchetypeModifiers(ItemStatProfile p, float t)
    {
        float slotWeight = p.Slot switch
        {
            SpiritEquipSlot.Chest => 1.15f,
            SpiritEquipSlot.Legs => 1.00f,
            SpiritEquipSlot.Gloves => 0.88f,
            _ => 0.88f
        };

        float w = t * slotWeight;
        p.DefensePercent += 0.7f + w * 2.2f;
        p.HealthPercent += 0.9f + w * 2.8f;

        switch (p.Archetype)
        {
            case GearArchetype.Warrior:
                p.AttackPercent += 0.5f + w * 1.6f;
                p.DefensePercent += 0.4f + w * 1.1f;
                break;
            case GearArchetype.Rogue:
                p.CritChancePercent += 0.5f + w * 1.5f;
                p.MoveSpeedPercent += 0.6f + w * 1.6f;
                break;
            case GearArchetype.Brute:
                p.AttackSpeedPercent += 0.6f + w * 1.8f;
                p.LifeLeechPercent += 0.4f + w * 1.1f;
                break;
            case GearArchetype.Scholar:
                p.AttackPercent += 0.5f + w * 1.5f;
                p.AttackSpeedPercent += 0.5f + w * 1.5f;
                break;
            default:
                if (p.Slot == SpiritEquipSlot.Gloves) p.AttackSpeedPercent += 0.5f + w * 1.2f;
                else if (p.Slot == SpiritEquipSlot.Footgear) p.MoveSpeedPercent += 0.7f + w * 1.5f;
                break;
        }
    }

    private static void ApplyAmuletArchetypeModifiers(ItemStatProfile p, float t)
    {
        p.AttackPercent += 1.0f + t * 3.2f;
        switch (p.Archetype)
        {
            case GearArchetype.Rogue:
                p.CritChancePercent += 1.2f + t * 3.2f;
                p.MoveSpeedPercent += 0.8f + t * 2.0f;
                break;
            case GearArchetype.Brute:
                p.LifeLeechPercent += 0.9f + t * 2.4f;
                p.AttackSpeedPercent += 1.0f + t * 2.8f;
                break;
            case GearArchetype.Warrior:
                p.DefensePercent += 1.0f + t * 2.8f;
                p.AttackPercent += 0.8f + t * 2.0f;
                break;
            default:
                p.CritChancePercent += 0.9f + t * 2.4f;
                p.AttackSpeedPercent += 0.9f + t * 2.6f;
                break;
        }
    }

    public static float SoftCap(float raw, float knee, float hardMax)
    {
        if (raw <= 0f)
            return 0f;
        if (raw <= knee)
            return raw;

        float excess = raw - knee;
        float span = MathF.Max(1f, hardMax - knee);
        return MathF.Min(hardMax, knee + span * (1f - MathF.Exp(-excess / span)));
    }

    // ITEM_EFFECT_RESOLUTION
    public static SpiritGearEffects ResolveItemEffect(SpiritEquipSlot slot, WeaponType weaponKind, GearArchetype archetype)
    {
        return slot switch
        {
            SpiritEquipSlot.Weapon => weaponKind switch
            {
                WeaponType.Sword or WeaponType.Twinblades => SpiritGearEffects.CleaveStrike,
                WeaponType.Axes => SpiritGearEffects.RendBleed,
                WeaponType.Mace or WeaponType.GreatSword => SpiritGearEffects.CrushingImpact,
                WeaponType.Spear or WeaponType.Whip => SpiritGearEffects.ArmorPiercer,
                WeaponType.Slashers or WeaponType.Daggers or WeaponType.Claws or WeaponType.Rapier => SpiritGearEffects.ShadowTempo,
                WeaponType.Scythe => SpiritGearEffects.SoulReap,
                _ => SpiritGearEffects.LongshotPrecision
            },
            SpiritEquipSlot.Chest or SpiritEquipSlot.Legs or SpiritEquipSlot.Gloves => archetype switch
            {
                GearArchetype.Rogue => SpiritGearEffects.RogueInstinct,
                GearArchetype.Brute => SpiritGearEffects.BruteSiphon,
                GearArchetype.Scholar => SpiritGearEffects.ScholarFocus,
                _ => SpiritGearEffects.BulwarkPlate
            },
            SpiritEquipSlot.Footgear => SpiritGearEffects.AgileStep,
            SpiritEquipSlot.MagicSource => SpiritGearEffects.ArcaneResonance,
            SpiritEquipSlot.Cloak => SpiritGearEffects.ShroudWard,
            SpiritEquipSlot.Headgear => SpiritGearEffects.CrownCommand,
            _ => SpiritGearEffects.None
        };
    }

    public static string GetShortEffectLabel(SpiritGearEffects singleFlag)
    {
        return singleFlag switch
        {
            SpiritGearEffects.CleaveStrike => global::AdvancedFollowers.Locale.Get("Girdap Kesisi"),
            SpiritGearEffects.RendBleed => global::AdvancedFollowers.Locale.Get("Zırh Yarma"),
            SpiritGearEffects.CrushingImpact => global::AdvancedFollowers.Locale.Get("Ezici Darbe"),
            SpiritGearEffects.ArmorPiercer => global::AdvancedFollowers.Locale.Get("Zırh Delici"),
            SpiritGearEffects.ShadowTempo => global::AdvancedFollowers.Locale.Get("Gölge Temposu"),
            SpiritGearEffects.SoulReap => global::AdvancedFollowers.Locale.Get("Ruh Hasadı"),
            SpiritGearEffects.LongshotPrecision => global::AdvancedFollowers.Locale.Get("Keskin Nişan"),
            SpiritGearEffects.BulwarkPlate => global::AdvancedFollowers.Locale.Get("Siper Zırhı"),
            SpiritGearEffects.AgileStep => global::AdvancedFollowers.Locale.Get("Çevik Adım"),
            SpiritGearEffects.ArcaneResonance => global::AdvancedFollowers.Locale.Get("Tılsım Rezonansı"),
            SpiritGearEffects.ShroudWard => global::AdvancedFollowers.Locale.Get("Pelerin Koruması"),
            SpiritGearEffects.RogueInstinct => global::AdvancedFollowers.Locale.Get("Avcı İçgüdüsü"),
            SpiritGearEffects.BruteSiphon => global::AdvancedFollowers.Locale.Get("Yıkıcı Sömürü"),
            SpiritGearEffects.ScholarFocus => global::AdvancedFollowers.Locale.Get("Bilgin Akışı"),
            SpiritGearEffects.CrownCommand => global::AdvancedFollowers.Locale.Get("Asil Otorite"),
            _ => string.Empty
        };
    }

    public static string BuildEffectsSummary(SpiritGearEffects flags, float potency)
    {
        if (flags == SpiritGearEffects.None)
            return Phrases.GearEffectsNone;

        int pct = Math.Clamp((int)MathF.Round(potency * 100f), 25, 100);
        var sb = new StringBuilder(192);
        sb.Append(string.Format(Phrases.Turkish, Phrases.GearEffectsPrefix, pct));
        bool first = true;
        SpiritGearEffects[] all =
        {
            SpiritGearEffects.CleaveStrike, SpiritGearEffects.RendBleed, SpiritGearEffects.CrushingImpact,
            SpiritGearEffects.ArmorPiercer, SpiritGearEffects.ShadowTempo, SpiritGearEffects.SoulReap,
            SpiritGearEffects.LongshotPrecision, SpiritGearEffects.BulwarkPlate, SpiritGearEffects.RogueInstinct,
            SpiritGearEffects.BruteSiphon, SpiritGearEffects.ScholarFocus, SpiritGearEffects.AgileStep,
            SpiritGearEffects.ArcaneResonance, SpiritGearEffects.ShroudWard, SpiritGearEffects.CrownCommand
        };

        for (int i = 0; i < all.Length; i++)
        {
            if ((flags & all[i]) == 0)
                continue;

            if (!first) sb.Append(" · ");
            sb.Append(GetShortEffectLabel(all[i]));
            first = false;
        }

        return sb.ToString();
    }
}
