using System;
using AdvancedFollowers.Roster;
using ProjectM;
using ProjectM.Shared;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Guardian
{
    private static Entity FindOwnerDownedBuff(EntityManager em, Entity owner)
    {
        if (!Bridge.Has<BuffBuffer>(em, owner))
            return Entity.Null;
        var buffs = em.GetBuffer<BuffBuffer>(owner);
        for (int i = 0; i < buffs.Length; i++)
        {
            var buff = buffs[i].Entity;
            if (Bridge.Exists(em, buff) && Bridge.Has<VampireDownedBuff>(em, buff))
                return buff;
        }
        return Entity.Null;
    }

    private static void ResetRescue(ActiveSpiritSession session)
    {
        session.RescueBuff = Entity.Null;
        session.RescueStartedAt = -1;
        session.RescueCompleted = false;
    }

    private static bool TryRescueOwner(EntityManager em, World world, in PlayerActor player,
        ActiveSpiritSession session, double now, float dt)
    {
        if (!session.IsVBlood || session.IsBatPhased || session.OwnerCharacter != player.CharacterEntity ||
            !player.UserComponent.IsConnected || !double.IsFinite(now) ||
            !Bridge.Has<PlayerCharacter>(em, player.CharacterEntity) ||
            !Bridge.TryRead<Health>(em, session.SpiritEntity, out var spiritHealth) ||
            spiritHealth.IsDead || !float.IsFinite(spiritHealth.Value) || spiritHealth.Value <= 0)
        {
            ResetRescue(session);
            return false;
        }

        var downed = FindOwnerDownedBuff(em, player.CharacterEntity);
        if (downed == Entity.Null)
        {
            ResetRescue(session);
            return false;
        }

        em.CompleteAllTrackedJobs();
        if (!Bridge.Exists(em, downed) || !Bridge.Has<VampireDownedBuff>(em, downed) ||
            !Bridge.TryRead<Health>(em, player.CharacterEntity, out var health))
        {
            ResetRescue(session);
            return false;
        }

        if (session.RescueBuff != downed)
        {
            session.RescueBuff = downed;
            session.RescueStartedAt = -1;
            session.RescueCompleted = false;
        }
        if (session.RescueCompleted)
            return true;

        session.FocusTarget = Entity.Null;
        session.FocusTargetName = string.Empty;
        session.CombatTarget = Entity.Null;
        ClearSpiritAggroBuffer(em, session.SpiritEntity);
        RestoreFollowState(em, session, player.CharacterEntity, CombatStance.Defensive, dt);

        if (!Bridge.TryReadPosition(em, player.CharacterEntity, out var ownerPosition) ||
            !Bridge.TryReadPosition(em, session.SpiritEntity, out var spiritPosition) ||
            !math.all(math.isfinite(ownerPosition)) || !math.all(math.isfinite(spiritPosition)) ||
            math.distancesq(ownerPosition.xz, spiritPosition.xz) > 16f ||
            MathF.Abs(ownerPosition.y - spiritPosition.y) > 1.8f)
        {
            session.RescueStartedAt = -1;
            return true;
        }

        if (session.RescueStartedAt < 0 || now < session.RescueStartedAt)
            session.RescueStartedAt = now;
        if (now - session.RescueStartedAt < 3)
            return true;

        if (!Summoner.TryGetActiveSession(player.PlatformId, out var active) || !ReferenceEquals(active, session) ||
            FindOwnerDownedBuff(em, player.CharacterEntity) != downed ||
            !Bridge.TryRead<Health>(em, session.SpiritEntity, out spiritHealth) || spiritHealth.IsDead ||
            spiritHealth.Value <= 0 || !float.IsFinite(health.MaxHealth._Value) || health.MaxHealth._Value <= 0)
        {
            ResetRescue(session);
            return true;
        }

        var original = health;
        health.Value = MathF.Min(health.MaxHealth._Value, MathF.Max(1f, health.MaxHealth._Value * 0.30f));
        health.MaxRecoveryHealth = MathF.Max(health.MaxRecoveryHealth, health.Value);
        if (!Bridge.TryWrite(em, player.CharacterEntity, in health))
            return true;
        try
        {
            DestroyUtility.Destroy(em, downed, DestroyDebugReason.TryRemoveBuff);
            session.RescueCompleted = true;
        }
        catch
        {
            Bridge.TryWrite(em, player.CharacterEntity, in original);
            session.RescueStartedAt = now;
            throw;
        }
        Bridge.SendChat(em, player.UserComponent, global::AdvancedFollowers.Locale.Get("V Kanı ruhun seni yeniden ayağa kaldırdı."));
        return true;
    }
}
