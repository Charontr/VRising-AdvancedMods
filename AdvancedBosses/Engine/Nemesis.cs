using System;
using System.Collections.Generic;
using AdvancedBosses.Lexicon;
using AdvancedBosses.Tuning;
using BepInEx.Logging;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public sealed class NemesisRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public int BaseLevel { get; set; }
    public int PromotedLevel { get; set; }
    public int Rank { get; set; } = 1;
    public float BaseMaxHealth { get; set; }
    public float BasePhysPower { get; set; }
    public float BaseSpellPower { get; set; }
    public float AnchorX { get; set; }
    public float AnchorZ { get; set; }
    public long ExpiresUnixSec { get; set; }
}

public static partial class Nemesis
{
    // STATE
    private static readonly List<NemesisRecord> Roster = new(8);
    private static readonly Dictionary<long, NemesisRecord> BoundEntities = new();
    private static EntityQuery _unitQuery;
    private static World? _queryWorld;
    private static bool _queryReady;
    private static bool _loaded;
    private static bool _dirty;

    // PLAYER_KILL_PROMOTION
    public static void TryPromoteKillerFromPlayerDeath(
        EntityManager em,
        World world,
        DeathEvent ev,
        ManualLogSource? log)
    {
        var knobs = Knobs.Instance;
        if (!knobs.EnableNemesisSystem.Value)
            return;

        EnsureLoaded();
        if (!TryResolveHostileKillerUnit(em, world, ev.Killer, ev.Source, out Entity killer, out int curLvl, out float3 pos, out string pName))
            return;

        long packed = Bridge.PackEntity(killer);
        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        if (BoundEntities.TryGetValue(packed, out var existing))
        {
            existing.Rank = Math.Min(3, existing.Rank + 1);
            existing.AnchorX = pos.x;
            existing.AnchorZ = pos.z;
            existing.ExpiresUnixSec = nowUnix + 2700;
            ApplyNemesisStats(em, killer, existing);
            _dirty = true;
            SaveIfDirty();
            log?.LogInfo(string.Format(Phrases.Turkish, Phrases.NemesisPromoted, pName, existing.Rank, existing.PromotedLevel));
            return;
        }

        PruneExpired(nowUnix);
        int maxAllowed = Math.Max(1, knobs.MaxActiveNemesis.Value);
        while (Roster.Count >= maxAllowed)
        {
            var oldest = Roster[0];
            Roster.RemoveAt(0);
            RemoveBoundByRecord(oldest);
        }

        float baseHp = Bridge.TryRead<Health>(em, killer, out var hp) ? MathF.Max(80f, hp.MaxHealth._Value) : 150f;
        float basePhys = Bridge.TryRead<UnitStats>(em, killer, out var st) ? st.PhysicalPower._Value : 15f;
        float baseSpell = Bridge.TryRead<UnitStats>(em, killer, out var st2) ? st2.SpellPower._Value : 15f;

        var rec = new NemesisRecord
        {
            PrefabGuid = Bridge.ReadPrefabGuid(em, killer)._Value,
            PrefabName = pName,
            BaseLevel = curLvl,
            PromotedLevel = curLvl,
            Rank = 1,
            BaseMaxHealth = baseHp,
            BasePhysPower = basePhys,
            BaseSpellPower = baseSpell,
            AnchorX = pos.x,
            AnchorZ = pos.z,
            ExpiresUnixSec = nowUnix + 2700
        };

        ApplyNemesisStats(em, killer, rec);
        Roster.Add(rec);
        BoundEntities[packed] = rec;
        _dirty = true;
        SaveIfDirty();

        log?.LogInfo(string.Format(Phrases.Turkish, Phrases.NemesisPromoted, pName, rec.Rank, rec.PromotedLevel));
    }

    // SLAIN_CONSUME
    public static bool TryConsumeSlainNemesis(Entity diedEntity, out int promotedLevel, out int rank)
    {
        promotedLevel = 10;
        rank = 1;

        long packed = Bridge.PackEntity(diedEntity);
        if (!BoundEntities.Remove(packed, out var rec))
            return false;

        promotedLevel = rec.PromotedLevel;
        rank = rec.Rank;
        Roster.Remove(rec);
        _dirty = true;
        SaveIfDirty();
        return true;
    }

    // HEARTBEAT_REBIND
    public static void Tick(EntityManager em, World world, List<float3> playerPositions)
    {
        if (!Knobs.Instance.EnableNemesisSystem.Value)
            return;

        EnsureLoaded();
        if (Roster.Count == 0)
            return;

        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        PruneExpired(nowUnix);

        var deadKeys = new List<long>();
        foreach (var kv in BoundEntities)
        {
            if (IsPackedEntityAlive(em, kv.Key, kv.Value.PrefabGuid, out float3 curPos))
            {
                kv.Value.AnchorX = curPos.x;
                kv.Value.AnchorZ = curPos.z;
            }
            else
            {
                deadKeys.Add(kv.Key);
            }
        }

        for (int i = 0; i < deadKeys.Count; i++)
            BoundEntities.Remove(deadKeys[i]);

        if (BoundEntities.Count >= Roster.Count || playerPositions.Count == 0)
        {
            SaveIfDirty();
            return;
        }

        EnsureQuery(em, world);
        if (_unitQuery.IsEmptyIgnoreFilter)
            return;

        var units = _unitQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int r = 0; r < Roster.Count; r++)
            {
                var rec = Roster[r];
                if (IsRecordCurrentlyBound(rec))
                    continue;

                float2 anchor = new(rec.AnchorX, rec.AnchorZ);
                bool playerNear = false;
                for (int p = 0; p < playerPositions.Count; p++)
                {
                    if (math.distancesq(playerPositions[p].xz, anchor) <= 135f * 135f)
                    {
                        playerNear = true;
                        break;
                    }
                }

                if (!playerNear)
                    continue;

                for (int u = 0; u < units.Length; u++)
                {
                    Entity cand = units[u];
                    long cKey = Bridge.PackEntity(cand);
                    if (BoundEntities.ContainsKey(cKey) || Bridge.ReadPrefabGuid(em, cand)._Value != rec.PrefabGuid)
                        continue;

                    if (Bridge.IsPlayerOwnedOrCompanion(em, cand) || !Bridge.TryRead<Health>(em, cand, out var hp) || hp.IsDead)
                        continue;

                    if (!Bridge.TryReadPosition(em, cand, out float3 cPos) || math.distancesq(cPos.xz, anchor) > 80f * 80f)
                        continue;

                    ApplyNemesisStats(em, cand, rec);
                    BoundEntities[cKey] = rec;
                    break;
                }
            }
        }
        finally
        {
            if (units.IsCreated)
                units.Dispose();
        }

        SaveIfDirty();
    }
}
