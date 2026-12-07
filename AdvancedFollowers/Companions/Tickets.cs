using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.Network;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Summoner
{
    // DEFERRED_SPAWN_STABILIZATION
    public static bool TryCompleteSpawnCallback(EntityManager em, World world, Entity spawnedEntity)
    {
        if (!Bridge.TryRead<LifeTime>(em, spawnedEntity, out var lt))
            return false;

        int key = (int)MathF.Round(lt.Duration);
        if (key < 840000 || key >= 890000)
            return false;

        if (!PendingTickets.TryRemove(key, out var ticket))
        {
            HideAndDestroySpiritEntity(em, Entity.Null, spawnedEntity);
            return true;
        }

        lt.Duration = 99999999f;
        lt.EndAction = LifeTimeEndAction.None;
        Bridge.TryWrite(em, spawnedEntity, in lt);

        if (!Bridge.Exists(em, ticket.Owner.CharacterEntity))
        {
            HideAndDestroySpiritEntity(em, Entity.Null, spawnedEntity);
            return true;
        }

        double now = Bridge.GetServerTime(world);
        ConfigureAlliedFollowerComponents(em, ticket.Owner.CharacterEntity, spawnedEntity);
        NeutralizeFreshSpawnCombatTriggers(em, ticket.Owner.CharacterEntity, spawnedEntity, ticket.Owner.PlatformId, now);

        PendingBindings[ticket.Owner.PlatformId] = new PendingSpawnTicket
        {
            Owner = ticket.Owner,
            SpiritId = ticket.SpiritId,
            SlotIndex = ticket.SlotIndex,
            PrefabGuid = ticket.PrefabGuid,
            InitialHpRatio = ticket.InitialHpRatio,
            Silent = ticket.Silent,
            CreatedAtServerTime = now,
            SpawnedEntity = spawnedEntity
        };
        return true;
    }

    public static void TickPendingBindings(EntityManager em, World world)
    {
        if (PendingBindings.IsEmpty)
            return;

        double now = Bridge.GetServerTime(world);
        foreach (var kv in PendingBindings)
        {
            var ticket = kv.Value;
            double age = now - ticket.CreatedAtServerTime;
            if (age > 3.0 && !Bridge.Exists(em, ticket.SpawnedEntity))
            {
                PendingBindings.TryRemove(kv.Key, out _);
                continue;
            }

            if (Bridge.Exists(em, ticket.Owner.CharacterEntity) && Bridge.Exists(em, ticket.SpawnedEntity))
                NeutralizeFreshSpawnCombatTriggers(em, ticket.Owner.CharacterEntity, ticket.SpawnedEntity, ticket.Owner.PlatformId, now);

            if (age < PostSpawnBindDelaySeconds)
                continue;

            if (!PendingBindings.TryRemove(kv.Key, out var readyTicket))
                continue;

            FinalizeBoundSpirit(em, world, readyTicket, now);
        }
    }

    private static void FinalizeBoundSpirit(EntityManager em, World world, PendingSpawnTicket ticket, double now)
    {
        Entity spawnedEntity = ticket.SpawnedEntity;
        if (!Bridge.Exists(em, spawnedEntity))
            return;

        var vault = Vault.Instance;
        if (vault == null || !Bridge.TryResolvePlayer(em, ticket.Owner.CharacterEntity, out var livePlayer) || !livePlayer.UserComponent.IsConnected)
        {
            DestroyUtility.Destroy(em, spawnedEntity, DestroyDebugReason.TryRemoveBuff);
            return;
        }

        var profile = vault.GetOrCreateProfile(livePlayer.PlatformId, livePlayer.CharacterName);
        int resolvedIdx = -1;
        for (int i = 0; i < profile.Pool.Count; i++)
        {
            if (profile.Pool[i].Id == ticket.SpiritId)
            {
                resolvedIdx = i;
                break;
            }
        }

        if (resolvedIdx < 0)
        {
            DestroyUtility.Destroy(em, spawnedEntity, DestroyDebugReason.TryRemoveBuff);
            return;
        }

        if (Bridge.TryReadPosition(em, livePlayer.CharacterEntity, out float3 ownerPos))
        {
            float3 bindPos = ownerPos + new float3(2.65f, 0f, -2.05f);
            Bridge.WritePosition(em, spawnedEntity, bindPos);
        }

        var spirit = profile.Pool[resolvedIdx];
        if (!Cargo.CanSummon(spirit))
        {
            HideAndDestroySpiritEntity(em, ticket.Owner.CharacterEntity, spawnedEntity);
            return;
        }
        ReadPristineUnitBaselines(
            em,
            world,
            new PrefabGUID(spirit.PrefabGuid),
            spawnedEntity,
            spirit.IsVBlood,
            spirit.CapturedMobLevel,
            out float baseHp,
            out float basePhys,
            out float baseSpell,
            out float baseWalk,
            out float baseRun,
            out float baseCircle,
            out float baseAtkSpd);

        ConfigureAlliedFollowerComponents(em, livePlayer.CharacterEntity, spawnedEntity);
        StripExploitComponents(em, spawnedEntity);
        Guardian.ClearSpiritAggroBuffer(em, spawnedEntity);
        PurgeAlliedInverseAggro(em, livePlayer.CharacterEntity, spawnedEntity, true, livePlayer.PlatformId, now);

        var session = new ActiveSpiritSession
        {
            PlatformId = livePlayer.PlatformId,
            CharacterName = livePlayer.CharacterName,
            OwnerCharacter = livePlayer.CharacterEntity,
            SpiritEntity = spawnedEntity,
            SpiritId = spirit.Id,
            SlotIndex = resolvedIdx,
            PrefabGuid = spirit.PrefabGuid,
            IsVBlood = spirit.IsVBlood,
            BaseMaxHealth = baseHp,
            BasePhysPower = basePhys,
            BaseSpellPower = baseSpell,
            BaseWalkSpeed = baseWalk,
            BaseRunSpeed = baseRun,
            BaseCircleSpeed = baseCircle,
            BaseAttackSpeed = baseAtkSpd,
            LastCombatTime = now - 10.0,
            SpawnedAtServerTime = now,
            AppliedStance = profile.Stance,
            IsBatPhased = false,
            SavedHpRatio = ticket.InitialHpRatio
        };

        ActiveByPlayer[livePlayer.PlatformId] = session;
        EntityToPlatformId[PackEntity(spawnedEntity)] = livePlayer.PlatformId;
        profile.ActiveSlotIndex = resolvedIdx;
        profile.SelectedSlotIndex = resolvedIdx;

        ApplySpiritStatsToEntity(em, profile, spirit, session, ticket.InitialHpRatio, world);
        Guardian.ApplyStanceToSpirit(em, spawnedEntity, livePlayer.CharacterEntity, profile.Stance);
        Guardian.SeedInitialCombatIfOwnerEngaged(em, world, livePlayer.CharacterEntity, session, profile.Stance, now);
        PurgeAlliedInverseAggro(em, livePlayer.CharacterEntity, spawnedEntity, true, livePlayer.PlatformId, now);

        float finalCurHp = Bridge.TryRead<Health>(em, spawnedEntity, out var afterHp) ? afterHp.Value : baseHp;
        float finalMaxHp = Bridge.TryRead<Health>(em, spawnedEntity, out var afterMax) ? afterMax.MaxHealth._Value : baseHp;

        vault.MarkDirty();
        vault.WriteHudSnapshot(profile, finalCurHp, finalMaxHp, false, string.Empty, livePlayer.CharacterEntity);

        if (!ticket.Silent)
        {
            Bridge.SendChat(
                em,
                livePlayer.UserComponent,
                string.Format(Phrases.Turkish, Phrases.MsgSummoned, spirit.DisplayName, spirit.Level, SpiritRecord.GetStanceLabel(profile.Stance)));
        }
    }

    private static void ReadPristineUnitBaselines(
        EntityManager em,
        World world,
        PrefabGUID unitGuid,
        Entity instanceEntity,
        bool isVBlood,
        int capturedMobLevel,
        out float baseHp,
        out float basePhys,
        out float baseSpell,
        out float baseWalk,
        out float baseRun,
        out float baseCircle,
        out float baseAtkSpeed)
    {
        Entity src = instanceEntity;
        try
        {
            var prefabSys = world.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();
            if (prefabSys != null && prefabSys._PrefabLookupMap.IsCreated &&
                prefabSys._PrefabLookupMap.GuidToEntityMap.IsCreated &&
                prefabSys._PrefabLookupMap.GuidToEntityMap.TryGetValue(unitGuid, out Entity prefabEnt) &&
                Bridge.Exists(em, prefabEnt))
            {
                src = prefabEnt;
            }
        }
        catch
        {
        }

        baseHp = Bridge.TryRead<Health>(em, src, out var hpComp) && hpComp.MaxHealth._Value > 10f ? hpComp.MaxHealth._Value : 160f;
        basePhys = Bridge.TryRead<UnitStats>(em, src, out var stComp) && stComp.PhysicalPower._Value > 1f ? stComp.PhysicalPower._Value : 20f;
        baseSpell = Bridge.TryRead<UnitStats>(em, src, out var spComp) && spComp.SpellPower._Value > 1f ? spComp.SpellPower._Value : 20f;
        baseWalk = Bridge.TryRead<AiMoveSpeeds>(em, src, out var aiComp) && aiComp.Walk._Value > 0.5f ? aiComp.Walk._Value : 3.2f;
        baseRun = Bridge.TryRead<AiMoveSpeeds>(em, src, out var aiRunComp) && aiRunComp.Run._Value > 1f ? aiRunComp.Run._Value : 6.2f;
        baseCircle = Bridge.TryRead<AiMoveSpeeds>(em, src, out var aiCirComp) && aiCirComp.Circle._Value > 0.5f ? aiCirComp.Circle._Value : 4.2f;
        baseAtkSpeed = Bridge.TryRead<AbilityBar_Shared>(em, src, out var abComp) && abComp.AbilityAttackSpeed._Value > 0.1f ? abComp.AbilityAttackSpeed._Value : 1.0f;

        int capLv = Math.Clamp(capturedMobLevel, 1, Formulas.GetMaxSpiritLevel());
        if (isVBlood)
        {
            float normalCurveHp = 135f + capLv * 4.1f;
            float normalCurvePow = 16f + capLv * 0.22f;
            baseHp = Math.Clamp(normalCurveHp, 145f, 510f);
            basePhys = Math.Clamp(normalCurvePow, 17f, 36f);
            baseSpell = Math.Clamp(normalCurvePow, 17f, 36f);
        }
        else
        {
            baseHp = Arsenal.SoftCap(baseHp, 480f, 680f);
            basePhys = Arsenal.SoftCap(basePhys, 34f, 46f);
            baseSpell = Arsenal.SoftCap(baseSpell, 34f, 46f);
        }
    }

    // DISMISS_AND_PERSISTENCE_CLEANUP
    public static void DismissActiveSpirit(EntityManager em, World world, in PlayerActor player, bool silent, bool immediateDestroy = false)
    {
        var vault = Vault.Instance;
        var profile = vault?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (profile != null)
            profile.SummonCooldownUntilUnixMs = 0;

        Auras.ClearPlayerDynamicSpeed(em, player.PlatformId, player.CharacterEntity);
        CancelPendingForPlayer(em, player.PlatformId, player.CharacterEntity);

        if (ActiveByPlayer.TryRemove(player.PlatformId, out var session))
        {
            if (session.SpiritEntity != Entity.Null)
            {
                EntityToPlatformId.TryRemove(PackEntity(session.SpiritEntity), out _);
                Reflexes.RemoveSpiritBrain(session.SpiritEntity);
                HideAndDestroySpiritEntity(em, session.OwnerCharacter, session.SpiritEntity);
            }

            if (profile != null)
            {
                string dismissedName = Phrases.HudBarTitle;
                for (int i = 0; i < profile.Pool.Count; i++)
                {
                    if (profile.Pool[i].Id == session.SpiritId)
                    {
                        dismissedName = profile.Pool[i].DisplayName;
                        break;
                    }
                }

                profile.ActiveSlotIndex = -1;
                vault!.MarkDirty();
                vault.WriteHudSnapshot(profile, 0f, 0f, false, string.Empty, player.CharacterEntity);

                if (!silent)
                    Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgDismissed, dismissedName));
            }
        }
        else if (profile != null)
        {
            profile.ActiveSlotIndex = -1;
            vault!.WriteHudSnapshot(profile, 0f, 0f, false, string.Empty, player.CharacterEntity);
        }
    }

    public static void ForcePurgeSpiritFromWorld(EntityManager em, World world, in PlayerActor player, SpiritRecord target)
    {
        em.CompleteAllTrackedJobs();

        foreach (var kv in PendingTickets)
        {
            var t = kv.Value;
            if (t.SpiritId == target.Id || (t.Owner.PlatformId == player.PlatformId && t.PrefabGuid == target.PrefabGuid))
                PendingTickets.TryRemove(kv.Key, out _);
        }

        if (PendingBindings.TryGetValue(player.PlatformId, out var pending) &&
            (pending.SpiritId == target.Id || pending.PrefabGuid == target.PrefabGuid))
        {
            if (PendingBindings.TryRemove(player.PlatformId, out var removed))
                HideAndDestroySpiritEntity(em, player.CharacterEntity, removed.SpawnedEntity);
        }

        if (ActiveByPlayer.TryGetValue(player.PlatformId, out var active) && active.SpiritId == target.Id)
            DismissActiveSpirit(em, world, in player, true, true);

        SweepOrphanSpirits(em, world, true);
    }

    public static void DismissDisconnectedUsers(EntityManager em, World world)
    {
        foreach (var kv in PendingBindings)
        {
            if (!Bridge.TryResolvePlayer(em, kv.Value.Owner.CharacterEntity, out var p) || !p.UserComponent.IsConnected)
            {
                if (PendingBindings.TryRemove(kv.Key, out var rem))
                    HideAndDestroySpiritEntity(em, Entity.Null, rem.SpawnedEntity);
            }
        }

        if (ActiveByPlayer.IsEmpty)
            return;

        var snapshots = new List<ActiveSpiritSession>(ActiveByPlayer.Values);
        for (int i = 0; i < snapshots.Count; i++)
        {
            var s = snapshots[i];
            if (!Bridge.TryResolvePlayer(em, s.OwnerCharacter, out var player) || !player.UserComponent.IsConnected)
            {
                var actor = new PlayerActor(s.OwnerCharacter, Entity.Null, default, s.PlatformId, s.CharacterName);
                DismissActiveSpirit(em, world, in actor, true, false);
            }
        }
    }

    public static void DismissAllForSaveOrShutdown(EntityManager em, World world)
    {
        em.CompleteAllTrackedJobs();

        foreach (var kv in PendingBindings)
        {
            if (PendingBindings.TryRemove(kv.Key, out var rem))
                HideAndDestroySpiritEntity(em, Entity.Null, rem.SpawnedEntity);
        }

        var snapshots = new List<ActiveSpiritSession>(ActiveByPlayer.Values);
        for (int i = 0; i < snapshots.Count; i++)
        {
            var s = snapshots[i];
            var actor = new PlayerActor(s.OwnerCharacter, Entity.Null, default, s.PlatformId, s.CharacterName);
            DismissActiveSpirit(em, world, in actor, true, true);
        }

        PendingTickets.Clear();
        PendingBindings.Clear();
        SweepOrphanSpirits(em, world, true);
        Vault.Instance?.FlushIfDirtyThrottled(true);
    }
}
