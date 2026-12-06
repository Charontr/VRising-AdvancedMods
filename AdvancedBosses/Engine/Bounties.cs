using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using AdvancedBosses.Tuning;
using ProjectM;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public static partial class Nemesis
{
    // STAT_EMPOWERMENT
    private static void ApplyNemesisStats(EntityManager em, Entity unit, NemesisRecord rec)
    {
        var k = Knobs.Instance;
        int rankStep = Math.Clamp(k.NemesisLevelBonus.Value, 1, 8);
        int bonusLvl = rankStep + (rec.Rank - 1) * 2;
        rec.PromotedLevel = Math.Min(92, rec.BaseLevel + bonusLvl);

        if (Bridge.TryRead<UnitLevel>(em, unit, out var ul))
        {
            ul.Level._Value = rec.PromotedLevel;
            Bridge.TryWrite(em, unit, in ul);
        }

        if (Bridge.TryRead<Health>(em, unit, out var hp))
        {
            float hpMult = Math.Clamp(k.NemesisHealthMult.Value, 1.2f, 3.5f) + (rec.Rank - 1) * 0.25f;
            float baseHp = rec.BaseMaxHealth > 50f ? rec.BaseMaxHealth : hp.MaxHealth._Value;
            float newMax = MathF.Round(baseHp * hpMult, 1);
            hp.MaxHealth._Value = newMax;
            hp.MaxRecoveryHealth = newMax;
            hp.Value = newMax;
            Bridge.TryWrite(em, unit, in hp);
        }

        if (Bridge.TryRead<UnitStats>(em, unit, out var stats))
        {
            float pMult = Math.Clamp(k.NemesisPowerMult.Value, 1.05f, 2.5f) + (rec.Rank - 1) * 0.10f;
            float bPhys = rec.BasePhysPower > 1f ? rec.BasePhysPower : stats.PhysicalPower._Value;
            float bSpell = rec.BaseSpellPower > 1f ? rec.BaseSpellPower : stats.SpellPower._Value;
            stats.PhysicalPower._Value = MathF.Round(bPhys * pMult, 2);
            stats.SpellPower._Value = MathF.Round(bSpell * pMult, 2);
            Bridge.TryWrite(em, unit, in stats);
        }

        if (Bridge.TryRead<AbilityBar_Shared>(em, unit, out var ab))
        {
            float spd = 1.06f + (rec.Rank - 1) * 0.04f;
            ab.PrimaryAttackSpeed._Value = MathF.Round(MathF.Max(0.8f, ab.PrimaryAttackSpeed._Value) * spd, 3);
            ab.AbilityAttackSpeed._Value = MathF.Round(MathF.Max(0.8f, ab.AbilityAttackSpeed._Value) * spd, 3);
            Bridge.TryWrite(em, unit, in ab);
        }
    }

    // KILLER_RESOLUTION
    private static bool TryResolveHostileKillerUnit(
        EntityManager em,
        World world,
        Entity primaryKiller,
        Entity fallbackSource,
        out Entity unit,
        out int level,
        out float3 pos,
        out string prefabName)
    {
        unit = Entity.Null;
        level = 0;
        pos = float3.zero;
        prefabName = string.Empty;

        Entity cur = primaryKiller != Entity.Null && Bridge.Exists(em, primaryKiller) ? primaryKiller : fallbackSource;
        for (int depth = 0; depth < 6 && cur != Entity.Null && Bridge.Exists(em, cur); depth++)
        {
            if (Bridge.TryRead<UnitLevel>(em, cur, out var ul) && Bridge.TryRead<Health>(em, cur, out var hp))
            {
                if (hp.IsDead || hp.MaxHealth._Value < 60f || ul.Level._Value < 10)
                    return false;

                if (Bridge.Has<VBloodUnit>(em, cur) || Bridge.IsPlayerOwnedOrCompanion(em, cur))
                    return false;

                if (!Bridge.TryReadPosition(em, cur, out pos))
                    return false;

                prefabName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, cur), world);
                if (string.IsNullOrEmpty(prefabName) || IsExcludedAmbient(prefabName))
                    return false;

                unit = cur;
                level = ul.Level._Value;
                return true;
            }

            if (Bridge.TryRead<EntityOwner>(em, cur, out var eo) && eo.Owner != Entity.Null && eo.Owner != cur)
            {
                cur = eo.Owner;
                continue;
            }

            if (Bridge.TryRead<Attach>(em, cur, out var att) && att.Parent != Entity.Null && att.Parent != cur)
            {
                cur = att.Parent;
                continue;
            }

            break;
        }

        return false;
    }

    private static bool IsExcludedAmbient(string name)
    {
        string u = name.ToUpperInvariant();
        return u.Contains("CARRIAGE") || u.Contains("CRITTER") || u.Contains("DEER") || u.Contains("MOOSE") ||
               u.Contains("HORSE") || u.Contains("COW") || u.Contains("SHEEP") || u.Contains("PIG") ||
               u.Contains("CHICKEN") || u.Contains("VILLAGER") || u.Contains("WORKER") || u.Contains("SERVANT");
    }

    // PERSISTENCE_AND_HELPERS
    private static bool IsPackedEntityAlive(EntityManager em, long packed, int expectedGuid, out float3 pos)
    {
        pos = float3.zero;
        Entity e = new() { Index = (int)(packed >> 32), Version = (int)(uint)packed };
        if (!Bridge.Exists(em, e) || Bridge.ReadPrefabGuid(em, e)._Value != expectedGuid)
            return false;

        if (!Bridge.TryRead<Health>(em, e, out var hp) || hp.IsDead)
            return false;

        return Bridge.TryReadPosition(em, e, out pos);
    }

    private static bool IsRecordCurrentlyBound(NemesisRecord rec)
    {
        foreach (var kv in BoundEntities)
            if (ReferenceEquals(kv.Value, rec) || kv.Value.Id == rec.Id)
                return true;
        return false;
    }

    private static void RemoveBoundByRecord(NemesisRecord rec)
    {
        long? found = null;
        foreach (var kv in BoundEntities)
            if (kv.Value.Id == rec.Id) { found = kv.Key; break; }
        if (found.HasValue)
            BoundEntities.Remove(found.Value);
    }

    private static void PruneExpired(long nowUnix)
    {
        for (int i = Roster.Count - 1; i >= 0; i--)
        {
            if (Roster[i].ExpiresUnixSec <= nowUnix)
            {
                RemoveBoundByRecord(Roster[i]);
                Roster.RemoveAt(i);
                _dirty = true;
            }
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            string path = Path.Combine(Knobs.Instance.DataDirectory, "nemesis_roster.json");
            if (!File.Exists(path)) return;
            var list = JsonSerializer.Deserialize<List<NemesisRecord>>(File.ReadAllText(path, Encoding.UTF8));
            if (list == null) return;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            for (int i = 0; i < list.Count; i++)
                if (list[i].ExpiresUnixSec > now)
                    Roster.Add(list[i]);
        }
        catch { }
    }

    private static void SaveIfDirty()
    {
        if (!_dirty) return;
        _dirty = false;
        try
        {
            string path = Path.Combine(Knobs.Instance.DataDirectory, "nemesis_roster.json");
            File.WriteAllText(path, JsonSerializer.Serialize(Roster), Encoding.UTF8);
        }
        catch { }
    }

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world) return;
        if (_queryReady && _queryWorld != null && _queryWorld != world)
        {
            try { _unitQuery.Dispose(); } catch { }
            _queryReady = false;
        }
        _unitQuery = Bridge.CreateQuery<UnitLevel>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        SaveIfDirty();
        Roster.Clear();
        BoundEntities.Clear();
        if (_queryReady)
        {
            try { _unitQuery.Dispose(); } catch { }
            _queryReady = false;
        }
        _queryWorld = null;
        _loaded = false;
    }
}
