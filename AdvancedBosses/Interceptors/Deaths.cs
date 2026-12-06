using System;
using System.Collections.Concurrent;
using AdvancedBosses.Engine;
using AdvancedBosses.Lexicon;
using AdvancedBosses.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Interceptors;

// DEATH_LOOT_AND_ROAMING_CHEST_HOOK
[HarmonyPatch(typeof(OnDeathSystem), nameof(OnDeathSystem.OnUpdate))]
public static class Deaths
{
    public static ManualLogSource? Log { get; set; }

    private static readonly ConcurrentDictionary<long, double> ProcessedDeaths = new();
    private static double _lastCleanupTime;

    [HarmonyPrefix]
    public static void Prefix(OnDeathSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            double now = Bridge.GetServerTime();
            CleanupOldEntries(now);

            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Bridge.TryRead<DeathEvent>(em, entities[i], out var ev) || !Bridge.Exists(em, ev.Died))
                        continue;

                    long packed = Bridge.PackEntity(ev.Died);
                    if (!ProcessedDeaths.TryAdd(packed, now))
                        continue;

                    if (Bridge.Has<PlayerCharacter>(em, ev.Died))
                    {
                        Nemesis.TryPromoteKillerFromPlayerDeath(em, world, ev, Log);
                        continue;
                    }

                    if (Bridge.IsPlayerOwnedOrCompanion(em, ev.Died))
                        continue;

                    if (!Bridge.TryReadPosition(em, ev.Died, out float3 deathPos))
                        continue;

                    if (Bridge.Has<VBloodUnit>(em, ev.Died))
                    {
                        int bossLevel = Bridge.TryRead<UnitLevel>(em, ev.Died, out var ul) ? ul.Level._Value : 20;
                        if (bossLevel >= 10)
                        {
                            if (Knobs.Instance.EnableVBloodDrops.Value)
                                Drops.DropVBloodLoot(em, deathPos, bossLevel);
                            Nexus.PublishBossDefeatRewards(em, world, deathPos, bossLevel, 1, 0);
                        }

                        continue;
                    }

                    if (Nemesis.TryConsumeSlainNemesis(ev.Died, out int nemesisLevel, out int nemesisRank))
                    {
                        Drops.DropNemesisLoot(em, deathPos, nemesisLevel, nemesisRank);
                        Nexus.PublishBossDefeatRewards(em, world, deathPos, nemesisLevel, 2, nemesisRank);
                        Log?.LogInfo(string.Format(Phrases.Turkish, Phrases.NemesisSlain, nemesisRank, nemesisLevel));
                        continue;
                    }

                    if (Patrols.TryConsumeDeadMiniBoss(ev.Died, out int miniBossLevel))
                    {
                        Drops.DropMiniBossLoot(em, deathPos, miniBossLevel);
                        Nexus.PublishBossDefeatRewards(em, world, deathPos, miniBossLevel, 3, 0);
                    }
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Deaths), ex.Message));
        }
    }

    private static void CleanupOldEntries(double now)
    {
        if (now - _lastCleanupTime < 30.0)
            return;

        _lastCleanupTime = now;
        foreach (var kv in ProcessedDeaths)
        {
            if (now - kv.Value > 60.0)
                ProcessedDeaths.TryRemove(kv.Key, out _);
        }
    }

    public static void Reset()
    {
        ProcessedDeaths.Clear();
        _lastCleanupTime = 0.0;
    }
}
