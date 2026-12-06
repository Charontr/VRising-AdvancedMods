using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.Network;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Summoner
{
    // ORPHAN_SWEEP_AND_SCALING
    public static bool IsStartupSweepFinished(World world) => _sweepWorld == world && _startupSweepCount >= 3;

    public static void TickStartupOrphanSweep(EntityManager em, World world)
    {
        if (_sweepWorld != world)
        {
            _sweepWorld = world;
            _sweepQueriesReady = false;
            _startupSweepCount = 0;
            _lastStartupSweepTime = 0.0;
        }

        if (_startupSweepCount >= 3)
            return;

        double now = Bridge.GetServerTime(world);
        if (_startupSweepCount > 0 && now - _lastStartupSweepTime < 1.5)
            return;

        _lastStartupSweepTime = now;
        _startupSweepCount++;
        SweepOrphanSpirits(em, world, false);
    }

    public static void SweepOrphanSpirits(EntityManager em, World world, bool immediateDestroy)
    {
        EnsureSweepQueries(em, world);

        if (!_playerQuery.IsEmptyIgnoreFilter)
        {
            var players = _playerQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < players.Length; i++)
                {
                    Entity pChar = players[i];
                    if (!Bridge.Has<FollowerBuffer>(em, pChar))
                        continue;

                    Entity allowedSpirit = Entity.Null;
                    Entity pendingSpirit = Entity.Null;
                    if (Bridge.TryResolvePlayer(em, pChar, out var actor))
                    {
                        if (ActiveByPlayer.TryGetValue(actor.PlatformId, out var activeSess))
                            allowedSpirit = activeSess.SpiritEntity;
                        if (PendingBindings.TryGetValue(actor.PlatformId, out var pendSess))
                            pendingSpirit = pendSess.SpawnedEntity;
                    }

                    var buf = em.GetBuffer<FollowerBuffer>(pChar);
                    for (int f = buf.Length - 1; f >= 0; f--)
                    {
                        Entity cand = buf[f].Entity._Entity;
                        if (cand == Entity.Null || !Bridge.Exists(em, cand))
                        {
                            buf.RemoveAt(f);
                            continue;
                        }

                        if (cand == allowedSpirit || cand == pendingSpirit || IsCharmedPrisoner(em, world, cand) || Bridge.Has<ServantEquipment>(em, cand))
                            continue;

                        if (!Bridge.TryRead<LifeTime>(em, cand, out var candLt) ||
                            candLt.EndAction != LifeTimeEndAction.None ||
                            candLt.Duration < 99000000f ||
                            candLt.Duration > 100500000f)
                        {
                            continue;
                        }

                        buf.RemoveAt(f);
                        HideAndDestroySpiritEntity(em, pChar, cand);
                    }
                }
            }
            finally
            {
                if (players.IsCreated)
                    players.Dispose();
            }
        }

        if (!_lifeHealthQuery.IsEmptyIgnoreFilter)
        {
            var units = _lifeHealthQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < units.Length; i++)
                {
                    Entity u = units[i];
                    if (!Bridge.Exists(em, u) || Bridge.Has<PlayerCharacter>(em, u))
                        continue;

                    if (!Bridge.TryRead<LifeTime>(em, u, out var lt))
                        continue;

                    if (lt.EndAction != LifeTimeEndAction.None || lt.Duration < 99000000f || lt.Duration > 100500000f)
                        continue;

                    if (TryGetSessionBySpiritEntity(u, out _) || IsPendingSpawnEntity(u) || IsCharmedPrisoner(em, world, u) || Bridge.Has<ServantEquipment>(em, u))
                        continue;

                    bool ownedByPlayer = (Bridge.TryRead<EntityOwner>(em, u, out var ownerCheck) && Bridge.Has<PlayerCharacter>(em, ownerCheck.Owner)) ||
                                         (Bridge.TryRead<Follower>(em, u, out var folCheck) && Bridge.Has<PlayerCharacter>(em, folCheck.Followed._Value));
                    if (!ownedByPlayer)
                        continue;

                    if (Bridge.TryRead<EntityOwner>(em, u, out var eo) && Bridge.Exists(em, eo.Owner))
                        Bridge.DetachFollowerFromOwner(em, eo.Owner, u);

                    HideAndDestroySpiritEntity(em, Entity.Null, u);
                }
            }
            finally
            {
                if (units.IsCreated)
                    units.Dispose();
            }
        }
    }

    public static bool IsPendingSpawnEntity(Entity entity)
    {
        foreach (var kv in PendingBindings)
        {
            if (kv.Value.SpawnedEntity == entity)
                return true;
        }

        return false;
    }

    private static bool IsCharmedPrisoner(EntityManager em, World world, Entity unit)
    {
        try
        {
            if (!Bridge.Has<BuffBuffer>(em, unit))
                return false;

            var buffs = em.GetBuffer<BuffBuffer>(unit);
            for (int i = 0; i < buffs.Length; i++)
            {
                string name = Bridge.ResolvePrefabName(buffs[i].PrefabGuid, world);
                if (name.Contains("Charm", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static void EnsureSweepQueries(EntityManager em, World world)
    {
        if (_sweepQueriesReady && _sweepWorld == world)
            return;

        _lifeHealthQuery = Bridge.CreateQuery<LifeTime, Movement, Health>(em);
        _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
        _sweepWorld = world;
        _sweepQueriesReady = true;
    }

}
