using System;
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
    // ECS_CONFIGURATION
    public static void ConfigureAlliedFollowerComponents(EntityManager em, Entity ownerChar, Entity spiritEntity)
    {
        Bridge.RemoveIfPresent<Disabled>(em, spiritEntity);

        if (!Bridge.Has<IgnoreInCombatBuff>(em, spiritEntity))
        {
            try { em.AddComponent(spiritEntity, ComponentType.ReadWrite(Il2CppType.Of<IgnoreInCombatBuff>())); }
            catch { }
        }

        if (Bridge.TryRead<FactionReference>(em, spiritEntity, out var spiritFaction))
        {
            spiritFaction.FactionGuid._Value = new PrefabGUID(PlayerFactionGuidHash);
            Bridge.TryWrite(em, spiritEntity, in spiritFaction);
        }

        if (Bridge.TryRead<TeamReference>(em, ownerChar, out var ownerTeamRef) &&
            Bridge.Exists(em, ownerTeamRef.Value._Value) &&
            Bridge.TryRead<TeamReference>(em, spiritEntity, out var spiritTeamRef))
        {
            spiritTeamRef.Value._Value = ownerTeamRef.Value._Value;
            Bridge.TryWrite(em, spiritEntity, in spiritTeamRef);
        }

        if (Bridge.TryRead<Team>(em, ownerChar, out var ownerTeam) &&
            Bridge.TryRead<Team>(em, spiritEntity, out var spiritTeam))
        {
            spiritTeam.Value = ownerTeam.Value;
            spiritTeam.FactionIndex = ownerTeam.FactionIndex;
            Bridge.TryWrite(em, spiritEntity, in spiritTeam);
        }

        if (!Bridge.Has<Minion>(em, spiritEntity))
        {
            var minion = default(Minion);
            minion.MasterDeathAction = MinionMasterDeathAction.None;
            minion.IncludeInMinionCount = false;
            minion.DisableDropsFromMinion = true;
            Bridge.AddOrWrite(em, spiritEntity, in minion);
        }

        var ownerComp = new EntityOwner { Owner = ownerChar };
        Bridge.TryWrite(em, spiritEntity, in ownerComp);

        var feedBlock = new BlockFeedBuff();
        Bridge.AddOrWrite(em, spiritEntity, in feedBlock);

        var preventDisable = default(CanPreventDisableWhenNoPlayersInRange);
        preventDisable.CanDisable._Value = false;
        Bridge.AddOrWrite(em, spiritEntity, in preventDisable);
        Bridge.RemoveIfPresent<DisableWhenNoPlayersInRange>(em, spiritEntity);
        Bridge.RemoveIfPresent<DisableWhenNoPlayersInRangeOfChunk>(em, spiritEntity);
        Bridge.RemoveIfPresent<ServantConvertable>(em, spiritEntity);
        Bridge.RemoveIfPresent<CharmSource>(em, spiritEntity);
        Bridge.RemoveIfPresent<Immortal>(em, spiritEntity);

        Bridge.AttachFollowerToOwner(em, ownerChar, spiritEntity);

        if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var aggro))
        {
            aggro.AggroAppliesCombatBuff = false;
            Bridge.TryWrite(em, spiritEntity, in aggro);
        }

        if (Bridge.TryRead<DynamicCollision>(em, spiritEntity, out var col))
        {
            col.AgainstPlayers.HardnessThreshold._Value = 0.65f;
            col.AgainstPlayers.PushStrengthMax._Value = 0.45f;
            col.AgainstPlayers.PushStrengthMin._Value = 0.22f;
            Bridge.TryWrite(em, spiritEntity, in col);
        }

        if (Bridge.TryRead<AlertModifiers>(em, spiritEntity, out var alertMods))
        {
            alertMods.CircleRadiusFactor._Value = 0f;
            alertMods.ConeRadiusFactor._Value = 0f;
            Bridge.TryWrite(em, spiritEntity, in alertMods);
        }

        if (Bridge.TryRead<GainAlertByVicinity>(em, spiritEntity, out var gainAlert))
        {
            gainAlert.Value.AggroValue = 0f;
            Bridge.TryWrite(em, spiritEntity, in gainAlert);
        }

        if (Bridge.TryRead<GainAggroByVicinity>(em, spiritEntity, out var gainVic))
        {
            gainVic.Value.AggroValue = 0f;
            Bridge.TryWrite(em, spiritEntity, in gainVic);
        }

        if (Bridge.TryRead<TakeDamageInSun>(em, spiritEntity, out var sun))
        {
            sun.SunDamageDisabled = true;
            sun.ChargeValue = 0f;
            sun.IsInSun = false;
            Bridge.TryWrite(em, spiritEntity, in sun);
        }
    }

    internal static void NeutralizeFreshSpawnCombatTriggers(
        EntityManager em,
        Entity ownerChar,
        Entity spiritEntity,
        ulong ownerPlatformId,
        double now)
    {
        if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer))
        {
            consumer.Active._Value = false;
            consumer.AggroAppliesCombatBuff = false;
            consumer.AggroTarget = default;
            consumer.AlertTarget = default;
            Bridge.TryWrite(em, spiritEntity, in consumer);
        }

        Guardian.ClearSpiritAggroBuffer(em, spiritEntity);
        PurgeAlliedInverseAggro(em, ownerChar, spiritEntity, true, ownerPlatformId, now);
    }

    public static bool PurgeAlliedInverseAggro(
        EntityManager em,
        Entity ownerChar,
        Entity explicitSpirit,
        bool removeSpuriousCombatBuff,
        ulong ownerPlatformId,
        double now)
    {
        if (!Bridge.Exists(em, ownerChar))
            return false;

        bool hasRealHostile = false;
        try
        {
            Bridge.TryRead<Team>(em, ownerChar, out var ownerTeam);
            if (Bridge.Has<InverseAggroBufferElement>(em, ownerChar))
            {
                var inv = em.GetBuffer<InverseAggroBufferElement>(ownerChar);
                for (int i = inv.Length - 1; i >= 0; i--)
                {
                    Entity cand = inv[i].Entity;
                    bool isAlliedOrDead =
                        cand == Entity.Null ||
                        cand == explicitSpirit ||
                        !Bridge.Exists(em, cand) ||
                        TryGetSessionBySpiritEntity(cand, out _) ||
                        IsPendingSpawnEntity(cand) ||
                        (Bridge.TryRead<Follower>(em, cand, out var cFol) && cFol.Followed._Value == ownerChar) ||
                        (Bridge.TryRead<Team>(em, cand, out var cTeam) && Team.IsAllies(ownerTeam, cTeam)) ||
                        (Bridge.TryRead<Health>(em, cand, out var cHp) && cHp.IsDead);

                    if (isAlliedOrDead)
                    {
                        inv.RemoveAt(i);
                        continue;
                    }

                    if (inv[i].ApplyCombatBuff)
                        hasRealHostile = true;
                }
            }

            if (removeSpuriousCombatBuff &&
                !hasRealHostile &&
                !Auras.WasPlayerRecentlyInRealCombat(ownerPlatformId, now, 5.5) &&
                Bridge.Has<BuffBuffer>(em, ownerChar))
            {
                var buffs = em.GetBuffer<BuffBuffer>(ownerChar);
                for (int i = buffs.Length - 1; i >= 0; i--)
                {
                    if (buffs[i].PrefabGuid._Value == PveCombatBuffHash && Bridge.Exists(em, buffs[i].Entity))
                        DestroyUtility.Destroy(em, buffs[i].Entity, DestroyDebugReason.TryRemoveBuff);
                }
            }
        }
        catch
        {
        }

        return hasRealHostile;
    }

    private static void StripExploitComponents(EntityManager em, Entity spiritEntity)
    {
        try
        {
            if (Bridge.Has<DropTableBuffer>(em, spiritEntity))
            {
                var buffer = em.GetBuffer<DropTableBuffer>(spiritEntity);
                for (int i = 0; i < buffer.Length; i++)
                {
                    var item = buffer[i];
                    item.DropTableGuid = PrefabGUID.Empty;
                    item.DropTrigger = DropTriggerType.OnSalvageDestroy;
                    item.RelicType = RelicType.None;
                    buffer[i] = item;
                }
            }

            if (Bridge.Has<SpawnPrefabOnGameplayEvent>(em, spiritEntity))
            {
                var spBuf = em.GetBuffer<SpawnPrefabOnGameplayEvent>(spiritEntity);
                for (int i = 0; i < spBuf.Length; i++)
                {
                    if (spBuf[i].SpawnPrefab._Value == MonsterFakePosGuidHash)
                    {
                        var ev = spBuf[i];
                        ev.SpawnPrefab = PrefabGUID.Empty;
                        spBuf[i] = ev;
                    }
                }
            }
        }
        catch
        {
        }

        if (Bridge.TryRead<BloodConsumeSource>(em, spiritEntity, out var blood))
        {
            blood.CanBeConsumed = false;
            Bridge.TryWrite(em, spiritEntity, in blood);
        }
    }

    // LIVE_STAT_SCALING
    public static void ApplySpiritStatsToEntity(
        EntityManager em,
        PlayerSoulProfile profile,
        SpiritRecord spirit,
        ActiveSpiritSession session,
        float? overrideHpRatio = null,
        World? explicitWorld = null)
    {
        if (!Bridge.Exists(em, session.SpiritEntity))
            return;

        var world = explicitWorld ?? Bridge.GetServerWorld();
        var gear = world is { IsCreated: true }
            ? Catalog.ComputeSpiritGear(em, world, spirit).Summary
            : session.GearSummary;

        session.GearSummary = gear;
        session.GearMoveSpeedBonusPct = gear.MoveSpeedPercent;

        int maxPool = Knobs.Instance?.MaxPoolSize.Value ?? 5;
        var syn = Blessings.EvaluateSynergies(profile.Pool, maxPool);
        float prestigeMult = Formulas.GetSpiritPrestigePowerFactor(spirit.PrestigeStars, spirit.IsShiny, syn.HasFullCircle);

        if (Bridge.TryRead<UnitLevel>(em, session.SpiritEntity, out var ul))
        {
            int gearDerivedLv = 1 + (int)MathF.Round(gear.TotalGearLevel * 1.10f);
            int capturedBaseLv = Math.Max(1, spirit.CapturedMobLevel);
            ul.Level._Value = Math.Clamp(Math.Max(capturedBaseLv, gearDerivedLv), 1, Formulas.GetMaxSpiritLevel());
            Bridge.TryWrite(em, session.SpiritEntity, in ul);
        }

        float rawMaxHp = session.BaseMaxHealth * prestigeMult * (1.0f + gear.HealthPercent * 0.01f);
        float targetMaxHp = MathF.Max(80f, MathF.Round(rawMaxHp, 1));

        if (Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp))
        {
            float currentRatio = overrideHpRatio ?? (hp.MaxHealth._Value > 1f ? math.clamp(hp.Value / hp.MaxHealth._Value, 0.05f, 1.0f) : 1.0f);
            hp.MaxHealth._Value = targetMaxHp;
            hp.MaxRecoveryHealth = targetMaxHp;
            hp.Value = MathF.Round(targetMaxHp * currentRatio, 1);
            Bridge.TryWrite(em, session.SpiritEntity, in hp);
        }

        float gearAtkMult = 1.0f + gear.AttackPercent * 0.01f;
        if (Bridge.TryRead<UnitStats>(em, session.SpiritEntity, out var stats))
        {
            stats.PhysicalPower._Value = MathF.Round(session.BasePhysPower * prestigeMult * gearAtkMult, 2);
            stats.SpellPower._Value = MathF.Round(session.BaseSpellPower * prestigeMult * gearAtkMult, 2);
            Bridge.TryWrite(em, session.SpiritEntity, in stats);
        }

        float hasteScale = Math.Clamp(1.0f + gear.AttackSpeedPercent * 0.01f, 0.90f, 1.55f);
        if (Bridge.TryRead<AbilityBar_Shared>(em, session.SpiritEntity, out var abBar))
        {
            abBar.AbilityAttackSpeed._Value = MathF.Round(session.BaseAttackSpeed * hasteScale, 3);
            abBar.PrimaryAttackSpeed._Value = MathF.Round(session.BaseAttackSpeed * hasteScale, 3);
            Bridge.TryWrite(em, session.SpiritEntity, in abBar);
        }

        float leechFactor = Math.Clamp(gear.LifeLeechPercent * 0.01f, 0f, 0.20f);
        if (Bridge.TryRead<LifeLeech>(em, session.SpiritEntity, out var leech))
        {
            leech.PrimaryLeechFactor._Value = leechFactor;
            leech.PhysicalLifeLeechFactor._Value = leechFactor;
            leech.SpellLifeLeechFactor._Value = leechFactor;
            Bridge.TryWrite(em, session.SpiritEntity, in leech);
        }
    }

    public static void ReindexAfterPoolRemoval(ulong platformId, PlayerSoulProfile profile)
    {
        if (!ActiveByPlayer.TryGetValue(platformId, out var session))
            return;

        int newIndex = -1;
        for (int i = 0; i < profile.Pool.Count; i++)
        {
            if (profile.Pool[i].Id == session.SpiritId)
            {
                newIndex = i;
                break;
            }
        }

        session.SlotIndex = newIndex;
        profile.ActiveSlotIndex = newIndex;
    }

    public static void UnregisterDeadSpirit(EntityManager em, Entity spiritEntity)
    {
        long packed = PackEntity(spiritEntity);
        if (EntityToPlatformId.TryRemove(packed, out ulong pid) && ActiveByPlayer.TryRemove(pid, out var session))
        {
            PurgeAlliedInverseAggro(em, session.OwnerCharacter, spiritEntity, false, pid, 0.0);
            Bridge.DetachFollowerFromOwner(em, session.OwnerCharacter, spiritEntity);
        }

        Reflexes.RemoveSpiritBrain(spiritEntity);
    }

    public static void Reset()
    {
        try
        {
            var world = Bridge.GetServerWorld();
            if (world is { IsCreated: true })
            {
                var em = world.EntityManager;
                foreach (var pend in PendingBindings.Values)
                {
                    if (Bridge.Exists(em, pend.SpawnedEntity))
                        DestroyUtility.Destroy(em, pend.SpawnedEntity, DestroyDebugReason.TryRemoveBuff);
                }

                foreach (var session in ActiveByPlayer.Values)
                {
                    Bridge.DetachFollowerFromOwner(em, session.OwnerCharacter, session.SpiritEntity);
                    if (Bridge.Exists(em, session.SpiritEntity))
                        DestroyUtility.Destroy(em, session.SpiritEntity, DestroyDebugReason.TryRemoveBuff);
                }
            }
        }
        catch
        {
        }

        PendingTickets.Clear();
        PendingBindings.Clear();
        ActiveByPlayer.Clear();
        EntityToPlatformId.Clear();
        _sweepWorld = null;
        _sweepQueriesReady = false;
        _startupSweepCount = 0;
        _lastStartupSweepTime = 0.0;
    }
}
