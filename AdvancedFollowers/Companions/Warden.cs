using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using ProjectM.Behaviours;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Guardian
{
    // AGGRO_PRUNING_AND_BAG_POLLING
    private static int CountLiveAggroTargets(
        EntityManager em,
        Entity ownerChar,
        Entity spiritEntity,
        Team playerTeam,
        float3 ownerPos)
    {
        try
        {
            bool hasOwnerPos = math.lengthsq(ownerPos) > 0.001f;
            int liveCount = 0;

            if (Bridge.Has<ExternalAggroBufferElement>(em, spiritEntity))
            {
                var extBuf = em.GetBuffer<ExternalAggroBufferElement>(spiritEntity);
                for (int i = extBuf.Length - 1; i >= 0; i--)
                {
                    Entity src = extBuf[i].Source;
                    if (!IsValidHostileTarget(em, src, ownerChar, spiritEntity, playerTeam, false) ||
                        (hasOwnerPos && Bridge.TryReadPosition(em, src, out float3 sPos) && math.distance(ownerPos.xz, sPos.xz) > 36f))
                    {
                        extBuf.RemoveAt(i);
                        continue;
                    }

                    liveCount++;
                }
            }

            if (!Bridge.Has<AggroBuffer>(em, spiritEntity))
                return liveCount;

            var buffer = em.GetBuffer<AggroBuffer>(spiritEntity);
            for (int i = 0; i < buffer.Length; i++)
            {
                Entity e = buffer[i].Entity;
                if (!IsValidHostileTarget(em, e, ownerChar, spiritEntity, playerTeam, false))
                    continue;

                if (hasOwnerPos && Bridge.TryReadPosition(em, e, out float3 ePos) && math.distance(ownerPos.xz, ePos.xz) > 36f)
                    continue;

                liveCount++;
            }

            return liveCount;
        }
        catch
        {
            return 0;
        }
    }

    public static void ClearSpiritAggroBuffer(EntityManager em, Entity spiritEntity)
    {
        if (!Bridge.Exists(em, spiritEntity))
            return;

        try
        {
            if (Bridge.Has<ExternalAggroBufferElement>(em, spiritEntity))
                em.GetBuffer<ExternalAggroBufferElement>(spiritEntity).Clear();

            if (Bridge.Has<AggroDamageHistoryBufferElement>(em, spiritEntity))
                em.GetBuffer<AggroDamageHistoryBufferElement>(spiritEntity).Clear();

            if (Bridge.Has<AggroBuffer>(em, spiritEntity))
                em.GetBuffer<AggroBuffer>(spiritEntity).Clear();

            if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer) && consumer.AggroTarget._Entity != Entity.Null)
            {
                consumer.AggroTarget = default;
                Bridge.TryWrite(em, spiritEntity, in consumer);
            }
        }
        catch
        {
        }
    }

    public static void TryRelocateIfFar(EntityManager em, Entity ownerChar, Entity spiritEntity, float thresholdMeters)
    {
        if (!Bridge.Exists(em, ownerChar) || !Bridge.Exists(em, spiritEntity))
            return;

        if (!Bridge.TryReadPosition(em, ownerChar, out float3 ownerPos) ||
            !Bridge.TryReadPosition(em, spiritEntity, out float3 spiritPos))
        {
            return;
        }

        if (math.distance(ownerPos, spiritPos) >= thresholdMeters)
        {
            float3 nearOwner = ownerPos + new float3(2.65f, 0f, -2.05f);
            Bridge.WritePosition(em, spiritEntity, nearOwner);

            if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer))
            {
                consumer.PreCombatPosition = nearOwner;
                Bridge.TryWrite(em, spiritEntity, in consumer);
            }
        }
    }

    // BAG_HUD_POLLING
    public static void TickPlayerBagSnapshots(EntityManager em, World world)
    {
        double now = Bridge.GetServerTime(world);
        if (now - _lastBagPollTime < 2.0)
            return;

        _lastBagPollTime = now;
        var vault = Vault.Instance;
        if (vault == null)
            return;

        EnsureQueries(em, world);
        if (_playerQuery.IsEmptyIgnoreFilter)
            return;

        var players = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity pChar = players[i];
                if (!Bridge.TryResolvePlayer(em, pChar, out var actor) || !actor.UserComponent.IsConnected)
                    continue;

                int hash = ComputePlayerBagChecksum(em, pChar);
                if (LastBagChecksums.TryGetValue(actor.PlatformId, out int prev) && prev == hash)
                    continue;

                LastBagChecksums[actor.PlatformId] = hash;
                var profile = vault.GetOrCreateProfile(actor.PlatformId, actor.CharacterName);

                float curHp = 0f, maxHp = 0f;
                bool bat = false;
                string focus = string.Empty;
                if (Summoner.TryGetActiveSession(actor.PlatformId, out var sess))
                {
                    bat = sess.IsBatPhased;
                    focus = sess.FocusTargetName;
                    if (Bridge.Exists(em, sess.SpiritEntity) && Bridge.TryRead<Health>(em, sess.SpiritEntity, out var hp))
                    {
                        curHp = hp.Value;
                        maxHp = hp.MaxHealth._Value;
                    }
                }

                vault.WriteHudSnapshot(profile, curHp, maxHp, bat, focus, pChar);
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }
    }

    private static int ComputePlayerBagChecksum(EntityManager em, Entity playerChar)
    {
        try
        {
            if (!Bridge.Has<InventoryInstanceElement>(em, playerChar))
                return 0;

            int h = 17;
            var instances = em.GetBuffer<InventoryInstanceElement>(playerChar);
            for (int instIdx = 0; instIdx < instances.Length; instIdx++)
            {
                Entity invEnt = instances[instIdx].ExternalInventoryEntity._Entity;
                if (!Bridge.Exists(em, invEnt) || !Bridge.Has<InventoryBuffer>(em, invEnt))
                    continue;

                var buf = em.GetBuffer<InventoryBuffer>(invEnt);
                for (int s = 0; s < buf.Length; s++)
                {
                    var e = buf[s];
                    if (e.Amount <= 0 || e.ItemType._Value == 0)
                        continue;

                    int dur = 100;
                    Entity itemEnt = e.ItemEntity._Entity;
                    if (itemEnt != Entity.Null && Bridge.TryRead<Durability>(em, itemEnt, out var d) && d.MaxDurability > 0.5f)
                        dur = (int)MathF.Round((d.Value / d.MaxDurability) * 100f);

                    h = unchecked(h * 31 + instIdx * 1009 + s * 37 + e.ItemType._Value ^ dur);
                }
            }

            return h;
        }
        catch
        {
            return 0;
        }
    }


    private static bool IsPlayerDominating(EntityManager em, World world, Entity playerChar)
    {
        try
        {
            if (Bridge.Has<BuffBuffer>(em, playerChar))
            {
                var buffs = em.GetBuffer<BuffBuffer>(playerChar);
                for (int i = 0; i < buffs.Length; i++)
                {
                    string bName = Bridge.ResolvePrefabName(buffs[i].PrefabGuid, world);
                    if (bName.Contains("Dominate", StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    // BAT_PHASE_AND_QUERIES
    private static bool IsPlayerInBatForm(EntityManager em, World world, Entity playerChar)
    {
        if (!Bridge.TryRead<Shapeshift>(em, playerChar, out var ss) || !ss.IsShapeshifted._Value)
            return false;

        try
        {
            if (Bridge.Has<BuffBuffer>(em, playerChar))
            {
                var buffs = em.GetBuffer<BuffBuffer>(playerChar);
                for (int i = 0; i < buffs.Length; i++)
                {
                    string bName = Bridge.ResolvePrefabName(buffs[i].PrefabGuid, world);
                    if (bName.Contains("BatVampire", StringComparison.OrdinalIgnoreCase) ||
                        bName.Contains("Shapeshift_Bat", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private static void PhaseOutForBatForm(
        EntityManager em,
        in PlayerActor player,
        PlayerSoulProfile profile,
        ActiveSpiritSession session)
    {
        if (Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp) && hp.MaxHealth._Value > 1f)
            session.SavedHpRatio = math.clamp(hp.Value / hp.MaxHealth._Value, 0.15f, 1.0f);

        session.IsBatPhased = true;
        Reflexes.RemoveSpiritBrain(session.SpiritEntity);
        Bridge.DetachFollowerFromOwner(em, player.CharacterEntity, session.SpiritEntity);
        ClearSpiritAggroBuffer(em, session.SpiritEntity);

        if (Bridge.Exists(em, session.SpiritEntity))
            DestroyUtility.Destroy(em, session.SpiritEntity, DestroyDebugReason.TryRemoveBuff);

        session.SpiritEntity = Entity.Null;

        string sName = session.SlotIndex >= 0 && session.SlotIndex < profile.Pool.Count
            ? profile.Pool[session.SlotIndex].DisplayName
            : Phrases.HudBarTitle;

        Vault.Instance?.WriteHudSnapshot(profile, 0f, 0f, true, string.Empty, player.CharacterEntity);
        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgBatPhasedOut, sName));
    }

    private static void PhaseInFromBatForm(
        EntityManager em,
        World world,
        in PlayerActor player,
        ActiveSpiritSession session)
    {
        int slot = session.SlotIndex;
        float ratio = session.SavedHpRatio;
        Summoner.DismissActiveSpirit(em, world, in player, true);

        if (Summoner.TrySummonSlot(em, world, in player, slot, ratio, true))
        {
            var profile = Vault.Instance?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
            string sName = profile != null && slot >= 0 && slot < profile.Pool.Count
                ? profile.Pool[slot].DisplayName
                : Phrases.HudBarTitle;
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgBatPhasedIn, sName));
        }
    }

    private static void MaintainAffiliationSunAndSpeed(EntityManager em, Entity playerChar, ActiveSpiritSession session)
    {
        Entity spiritEntity = session.SpiritEntity;

        Bridge.RemoveIfPresent<Disabled>(em, spiritEntity);

        if (Bridge.TryRead<FactionReference>(em, spiritEntity, out var spiritFaction) &&
            spiritFaction.FactionGuid._Value._Value != Summoner.PlayerFactionGuidHash)
        {
            spiritFaction.FactionGuid._Value = new PrefabGUID(Summoner.PlayerFactionGuidHash);
            Bridge.TryWrite(em, spiritEntity, in spiritFaction);
        }

        if (Bridge.TryRead<TeamReference>(em, playerChar, out var ownerTeamRef) &&
            Bridge.Exists(em, ownerTeamRef.Value._Value) &&
            Bridge.TryRead<TeamReference>(em, spiritEntity, out var spiritTeamRef) &&
            spiritTeamRef.Value._Value != ownerTeamRef.Value._Value)
        {
            spiritTeamRef.Value._Value = ownerTeamRef.Value._Value;
            Bridge.TryWrite(em, spiritEntity, in spiritTeamRef);
        }

        if (Bridge.TryRead<Team>(em, playerChar, out var ownerTeam) &&
            Bridge.TryRead<Team>(em, spiritEntity, out var spiritTeam) &&
            (spiritTeam.Value != ownerTeam.Value || spiritTeam.FactionIndex != ownerTeam.FactionIndex))
        {
            spiritTeam.Value = ownerTeam.Value;
            spiritTeam.FactionIndex = ownerTeam.FactionIndex;
            Bridge.TryWrite(em, spiritEntity, in spiritTeam);
        }

        if (Bridge.TryRead<Follower>(em, spiritEntity, out var fol) && fol.Followed._Value != playerChar)
            Bridge.AttachFollowerToOwner(em, playerChar, spiritEntity);

        if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer) && consumer.AggroAppliesCombatBuff)
        {
            consumer.AggroAppliesCombatBuff = false;
            Bridge.TryWrite(em, spiritEntity, in consumer);
        }

        Summoner.PurgeAlliedInverseAggro(em, playerChar, spiritEntity, false, session.PlatformId, Bridge.GetServerTime());

        if (Bridge.TryRead<TakeDamageInSun>(em, spiritEntity, out var sun) && !sun.SunDamageDisabled)
        {
            sun.SunDamageDisabled = true;
            sun.ChargeValue = 0f;
            sun.IsInSun = false;
            Bridge.TryWrite(em, spiritEntity, in sun);
        }

        float playerSpeed = 0f;
        if (Bridge.TryRead<Movement>(em, playerChar, out var pMov))
            playerSpeed = pMov.Speed._Value;

        float distToOwner = 8f;
        if (Bridge.TryReadPosition(em, playerChar, out float3 oPos) && Bridge.TryReadPosition(em, spiritEntity, out float3 sPos))
            distToOwner = math.distance(oPos.xz, sPos.xz);

        bool inCombat = Bridge.GetServerTime() - session.LastCombatTime < 2.4 ||
                        (Bridge.TryRead<Follower>(em, spiritEntity, out var fMode) && fMode.ModeModifiable._Value == (int)FollowMode.Patrol);

        float gearMoveMult = 1.0f + session.GearMoveSpeedBonusPct * 0.01f;
        float fullRun = MathF.Min(16.5f, MathF.Max(session.BaseRunSpeed * gearMoveMult, playerSpeed * 1.12f));
        float targetWalk = MathF.Max(session.BaseWalkSpeed * gearMoveMult, fullRun * 0.56f);
        float targetRun = (!inCombat && distToOwner <= 6.2f)
            ? MathF.Max(3.6f, MathF.Min(fullRun, MathF.Max(targetWalk * 1.15f, playerSpeed * 0.90f)))
            : fullRun;
        float targetCircle = MathF.Max(session.BaseCircleSpeed * gearMoveMult, targetWalk * 0.92f);

        if (Bridge.TryRead<AiMoveSpeeds>(em, spiritEntity, out var aiSpeeds) &&
            (MathF.Abs(aiSpeeds.Run._Value - targetRun) > 0.15f || MathF.Abs(aiSpeeds.Walk._Value - targetWalk) > 0.15f))
        {
            aiSpeeds.Run._Value = targetRun;
            aiSpeeds.Walk._Value = targetWalk;
            aiSpeeds.Return._Value = fullRun;
            aiSpeeds.Circle._Value = targetCircle;
            Bridge.TryWrite(em, spiritEntity, in aiSpeeds);
        }
    }

}
