using System;
using System.Collections.Generic;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Behaviours;
using ProjectM.Gameplay.Systems;
using ProjectM.Shared;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

// STAT_CHANGE_HOOK
[HarmonyPatch(typeof(StatChangeSystem), nameof(StatChangeSystem.OnUpdate))]
public static class Battles
{
    public static ManualLogSource? Log { get; set; }
    private static readonly List<(Entity, StatChangeEvent)> StatBatch = new(64);

    [HarmonyPrefix]
    public static void Prefix(StatChangeSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Summoner.HasActiveSessions)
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
            StatBatch.Clear();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (Bridge.TryRead<StatChangeEvent>(em, entities[i], out var ev))
                        StatBatch.Add((entities[i], ev));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            if (StatBatch.Count > 0)
            {
                Auras.ProcessStatChangeBatch(em, world, StatBatch);
                StatBatch.Clear();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Battles), ex.Message));
        }
    }
}

// BEHAVIOUR_STATE_TRANSITION_HOOK
[HarmonyPatch(typeof(CreateGameplayEventOnBehaviourStateChangedSystem), nameof(CreateGameplayEventOnBehaviourStateChangedSystem.OnUpdate))]
public static class StateTransitionPatch
{
    [HarmonyPrefix]
    public static void Prefix(CreateGameplayEventOnBehaviourStateChangedSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Summoner.HasActiveSessions)
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance.__query_221632411_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity evEntity = entities[i];
                    if (!Bridge.TryRead<BehaviourTreeStateChangedEvent>(em, evEntity, out var ev))
                        continue;

                    if (!Summoner.TryGetSessionBySpiritEntity(ev.Entity, out var session) ||
                        session.IsBatPhased ||
                        !Bridge.Exists(em, session.OwnerCharacter) ||
                        !Bridge.Exists(em, ev.Entity))
                    {
                        continue;
                    }

                    if (ev.NewState == GenericEnemyState.Return)
                    {
                        if (Bridge.TryRead<BehaviourTreeState>(em, ev.Entity, out var btFollow))
                        {
                            btFollow.Value = GenericEnemyState.Follow;
                            Bridge.TryWrite(em, ev.Entity, in btFollow);
                        }

                        ev.NewState = GenericEnemyState.Follow;
                        Bridge.TryWrite(em, evEntity, in ev);
                        Guardian.UpdateSpiritPreCombatPosition(em, session.OwnerCharacter, ev.Entity);
                    }
                    else if (ev.NewState == GenericEnemyState.Idle)
                    {
                        Guardian.TryRelocateIfFar(em, session.OwnerCharacter, session.SpiritEntity, 25f);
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
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(StateTransitionPatch), ex.Message));
        }
    }
}

// COMBAT_BUFF_AGGRO_SYNC_HOOK
[HarmonyPatch(typeof(BuffSystem_Spawn_Server), nameof(BuffSystem_Spawn_Server.OnUpdate))]
public static class CombatBuffPatch
{
    private const int PveCombatBuffHash = 581443919;
    private const int PvpCombatBuffHash = 697061868;
    private const int CombatStanceBuffHash = -952067173;
    private const int DraculaReturnHideBuffHash = 404387047;
    private static readonly List<Entity> ToDestroyBuffs = new(4);

    [HarmonyPrefix]
    public static void Prefix(BuffSystem_Spawn_Server __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || (!Summoner.HasActiveSessions && !Summoner.HasPendingBindings))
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
            double now = Bridge.GetServerTime(world);
            ToDestroyBuffs.Clear();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity buffEntity = entities[i];
                    if (!Bridge.TryRead<Buff>(em, buffEntity, out var buff) || !Bridge.Exists(em, buff.Target))
                        continue;

                    int hash = Bridge.ReadPrefabGuid(em, buffEntity)._Value;
                    if (hash == PveCombatBuffHash && Bridge.TryResolvePlayer(em, buff.Target, out var pActor))
                    {
                        Summoner.TryGetActiveSession(pActor.PlatformId, out var aSess);
                        bool hasHostile = Summoner.PurgeAlliedInverseAggro(em, buff.Target, aSess?.SpiritEntity ?? Entity.Null, false, pActor.PlatformId, now);
                        if (!hasHostile && !Auras.WasPlayerRecentlyInRealCombat(pActor.PlatformId, now, 5.5))
                            ToDestroyBuffs.Add(buffEntity);
                        else
                            Guardian.HandleOwnerEnteredCombatBuff(em, world, buff.Target);
                    }
                    else if (hash is PvpCombatBuffHash or CombatStanceBuffHash && Bridge.Has<PlayerCharacter>(em, buff.Target))
                    {
                        Guardian.HandleOwnerEnteredCombatBuff(em, world, buff.Target);
                    }
                    else if (hash == DraculaReturnHideBuffHash && Summoner.TryGetSessionBySpiritEntity(buff.Target, out _))
                    {
                        ToDestroyBuffs.Add(buffEntity);
                    }
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            if (ToDestroyBuffs.Count > 0)
            {
                em.CompleteAllTrackedJobs();
                for (int i = 0; i < ToDestroyBuffs.Count; i++)
                {
                    if (Bridge.Exists(em, ToDestroyBuffs[i]))
                        DestroyUtility.Destroy(em, ToDestroyBuffs[i], DestroyDebugReason.TryRemoveBuff);
                }
                ToDestroyBuffs.Clear();
            }
        }
        catch (Exception ex)
        {
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(CombatBuffPatch), ex.Message));
        }
    }
}

// COMBAT_BUFF_DESTROY_HOOK
[HarmonyPatch(typeof(UpdateBuffsBuffer_Destroy), nameof(UpdateBuffsBuffer_Destroy.OnUpdate))]
public static class CombatBuffDestroyPatch
{
    private const int PveCombatBuffHash = 581443919;

    [HarmonyPostfix]
    public static void Postfix(UpdateBuffsBuffer_Destroy __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Summoner.HasActiveSessions)
            return;

        try
        {
            if (!Bridge.IsServerWorld(__instance.World))
                return;

            var query = __instance.__query_401358717_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity buffEntity = entities[i];
                    if (Bridge.ReadPrefabGuid(em, buffEntity)._Value != PveCombatBuffHash)
                        continue;

                    if (Bridge.TryRead<Buff>(em, buffEntity, out var buff) && Bridge.Has<PlayerCharacter>(em, buff.Target))
                        Guardian.HandleOwnerExitedCombatBuff(em, buff.Target);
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
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(CombatBuffDestroyPatch), ex.Message));
        }
    }
}
