using System;
using System.Collections.Generic;
using AdvancedLoot.Tuning;
using ProjectM;
using ProjectM.Network;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedLoot.Engine;

public static class Context
{
    // STATE
    private static readonly System.Random Rng = new();
    private static readonly string[] EliteUnitTokens =
    {
        "PALADIN", "KNIGHT", "CAPTAIN", "LIEUTENANT", "GOLEM", "DRACULA",
        "EXANGUINATOR", "PYROMANCER", "LIGHTWEAVER", "BISHOP", "MUTANT",
        "WEREWOLF", "NIGHTMARSHAL", "NECROMANCER", "ABOMINATION", "BERSERKER"
    };

    private static EntityQuery _playerQuery;
    private static World? _queryWorld;
    private static bool _queryReady;

    // SMART_TIER_CONTEXT
    public static int ResolveSmartTier(
        EntityManager em,
        World world,
        float3 worldPos,
        int regionTier,
        bool allowStepUp,
        out int playerGearTier)
    {
        int clampedRegion = Math.Clamp(regionTier, 1, 4);
        playerGearTier = clampedRegion;

        if (!Knobs.Instance.EnableSmartLootContext.Value)
            return clampedRegion;

        if (!TrySamplePlayerGearLevel(em, world, worldPos, out float gearLvl, out _, out bool isNearby))
            return clampedRegion;

        playerGearTier = GearLevelToTier(gearLvl);
        if (!allowStepUp)
            return clampedRegion;

        if (isNearby && playerGearTier > clampedRegion)
            return Math.Clamp(clampedRegion + 1, 1, 4);

        return clampedRegion;
    }

    public static bool IsObsoleteFillerItem(PrefabGUID guid, World world, int effectiveTier)
    {
        if (!Knobs.Instance.EnableSmartLootContext.Value || effectiveTier < 3)
            return false;

        string name = Bridge.ResolvePrefabName(guid, world);
        if (string.IsNullOrEmpty(name))
            return false;

        string u = name.ToUpperInvariant();
        if (u.Contains("RESEARCH_PAPER") || u.Contains("COIN_COPPER"))
            return true;

        return effectiveTier >= 4 && u.Contains("COPPERINGOT");
    }

    // ELITE_CONTEXTUAL_DROP
    public static void TryDropContextualEliteLoot(EntityManager em, World world, Entity diedUnit)
    {
        var knobs = Knobs.Instance;
        if (!knobs.EnableSmartLootContext.Value || !Classifier.IsReady)
            return;

        float baseChance = Math.Clamp(knobs.EliteContextDropChance.Value, 0f, 1f);
        if (baseChance <= 0.001f)
            return;

        if (!Bridge.Exists(em, diedUnit) || Bridge.Has<VBloodUnit>(em, diedUnit) || Bridge.IsPlayerOwnedOrCompanion(em, diedUnit))
            return;

        if (!Bridge.TryRead<UnitLevel>(em, diedUnit, out var ul) || ul.Level._Value < 24)
            return;

        if (!Bridge.TryRead<Health>(em, diedUnit, out var hp) || hp.MaxHealth._Value < 230f)
            return;

        if (!Bridge.TryReadPosition(em, diedUnit, out float3 deathPos))
            return;

        string pName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, diedUnit), world);
        if (string.IsNullOrEmpty(pName) || IsExcludedNonElite(pName))
            return;

        int regionTier = Regions.MapRegionToTier(Regions.ResolveRegion(deathPos));
        int expectedMinLvl = regionTier switch { 4 => 68, 3 => 52, 2 => 36, _ => 24 };
        bool isNamedElite = MatchesEliteToken(pName);
        if (!isNamedElite && hp.MaxHealth._Value < 340f && ul.Level._Value < expectedMinLvl + 6)
            return;

        if (!TrySamplePlayerGearLevel(em, world, deathPos, out float nearGear, out ulong nearPid, out bool hasNearPlayer) || !hasNearPlayer)
            return;

        Nexus.GetPlayerLootBoost(nearPid, out float crossRareBonus, out float crossStackScale);
        float finalChance = Math.Min(0.55f, (isNamedElite ? Math.Min(0.38f, baseChance * 1.25f) : baseChance) + crossRareBonus);
        double roll;
        lock (Rng) roll = Rng.NextDouble();
        if (roll >= finalChance)
            return;

        int unitTier = ul.Level._Value >= 74 ? 4 : ul.Level._Value >= 56 ? 3 : ul.Level._Value >= 38 ? 2 : 1;
        int gearTier = GearLevelToTier(nearGear);
        int smartTier = Math.Clamp(gearTier > unitTier ? unitTier + 1 : unitTier, 1, 4);
        var bucket = Classifier.GetBucket(smartTier);

        List<LootEntry> chosenPool;
        double pick;
        lock (Rng) pick = Rng.NextDouble();

        if (pick < 0.45 && bucket.Materials.Count > 0) chosenPool = bucket.Materials;
        else if (pick < 0.68 && bucket.Research.Count > 0) chosenPool = bucket.Research;
        else if (pick < 0.86 && bucket.Coins.Count > 0) chosenPool = bucket.Coins;
        else chosenPool = bucket.Gems.Count > 0 ? bucket.Gems : bucket.Materials;

        SpawnSingleGroundDrop(em, deathPos, chosenPool, crossStackScale);
    }

    private static void SpawnSingleGroundDrop(EntityManager em, float3 pos, List<LootEntry> pool, float stackScale = 1.0f)
    {
        if (pool.Count == 0)
            return;

        LootEntry item;
        int qty;
        lock (Rng)
        {
            item = pool[Rng.Next(pool.Count)];
            int raw = item.MinQty >= item.MaxQty ? item.MinQty : Rng.Next(item.MinQty, item.MaxQty + 1);
            qty = Math.Max(1, (int)MathF.Round(raw * 0.65f * stackScale));
        }

        try
        {
            Entity ev = em.CreateEntity();
            var drop = new DropItemAroundPosition
            {
                Position = pos,
                ItemHash = item.Guid,
                Amount = qty,
                DontMerge = false
            };
            Bridge.AddOrWrite(em, ev, in drop);
        }
        catch
        {
        }
    }

    // PLAYER_GEAR_SAMPLING
    public static bool TrySamplePlayerGearLevel(EntityManager em, World world, float3 refPos, out float gearLevel, out ulong platformId, out bool isNearby)
    {
        gearLevel = 0f;
        platformId = 0;
        isNearby = false;

        EnsureQuery(em, world);
        if (_playerQuery.IsEmptyIgnoreFilter)
            return false;

        float bestDistSq = float.MaxValue;
        float fallbackHighest = -1f;
        ulong fallbackPid = 0;
        var players = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity p = players[i];
                if (!Bridge.TryRead<PlayerCharacter>(em, p, out var pc) || pc.UserEntity == Entity.Null)
                    continue;

                if (!Bridge.TryRead<User>(em, pc.UserEntity, out var usr) || !usr.IsConnected)
                    continue;

                float g = 10f;
                if (Bridge.TryRead<Equipment>(em, p, out var eq))
                    g = MathF.Max(10f, eq.WeaponLevel._Value + eq.ArmorLevel._Value + eq.SpellLevel._Value);

                if (g > fallbackHighest)
                {
                    fallbackHighest = g;
                    fallbackPid = usr.PlatformId;
                }

                if (Bridge.TryReadPosition(em, p, out float3 pPos))
                {
                    float dSq = math.distancesq(pPos.xz, refPos.xz);
                    if (dSq <= 145f * 145f && dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        gearLevel = g;
                        platformId = usr.PlatformId;
                        isNearby = true;
                    }
                }
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }

        if (isNearby)
            return true;

        if (fallbackHighest > 0f)
        {
            gearLevel = fallbackHighest;
            platformId = fallbackPid;
            return true;
        }

        return false;
    }

    private static int GearLevelToTier(float gearLevel)
    {
        if (gearLevel >= 74f) return 4;
        if (gearLevel >= 54f) return 3;
        if (gearLevel >= 32f) return 2;
        return 1;
    }

    private static bool MatchesEliteToken(string prefabName)
    {
        string u = prefabName.ToUpperInvariant();
        for (int i = 0; i < EliteUnitTokens.Length; i++)
            if (u.Contains(EliteUnitTokens[i], StringComparison.Ordinal))
                return true;
        return false;
    }

    private static bool IsExcludedNonElite(string prefabName)
    {
        string u = prefabName.ToUpperInvariant();
        return u.Contains("CARRIAGE") || u.Contains("CRITTER") || u.Contains("HORSE") ||
               u.Contains("DEER") || u.Contains("MOOSE") || u.Contains("COW") ||
               u.Contains("VILLAGER") || u.Contains("WORKER") || u.Contains("SERVANT");
    }

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        if (_queryReady && _queryWorld != null && _queryWorld != world)
        {
            try { _playerQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        if (_queryReady)
        {
            try { _playerQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _queryWorld = null;
    }
}
