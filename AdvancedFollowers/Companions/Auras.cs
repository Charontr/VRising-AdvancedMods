using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Auras
{
    // STATE
    private static readonly ConcurrentDictionary<ulong, (Entity CharEntity, float AppliedSpeedDelta)> PlayerSpeedDeltas = new();
    private static readonly ConcurrentDictionary<ulong, double> PlayerLastCombatTimes = new();
    private static readonly ConcurrentDictionary<long, (float OriginalSpeed, double ExpireTime)> ChilledEnemies = new();
    private static readonly System.Random Rng = new();

    public static bool WasPlayerRecentlyInRealCombat(ulong platformId, double now, double windowSeconds = 5.5)
    {
        if (platformId == 0 || now <= 0.0)
            return false;

        return PlayerLastCombatTimes.TryGetValue(platformId, out double last) && now - last <= windowSeconds;
    }

    // STAT_CHANGE_PROCESSING
    public static void ProcessStatChangeBatch(
        EntityManager em,
        World world,
        List<(Entity EventEntity, StatChangeEvent EventData)> batch)
    {
        double now = Bridge.GetServerTime(world);

        for (int i = 0; i < batch.Count; i++)
        {
            var (evEntity, ev) = batch[i];
            if (ev.StatType != StatType.Health || ev.Change >= -0.05f || !Bridge.Exists(em, ev.Entity))
                continue;

            bool hasRootActor = Bridge.TryTraceRootActor(em, ev.Source, Entity.Null, out var attackerPlayer, out Entity responsibleSpirit);
            if (hasRootActor)
            {
                if (responsibleSpirit != Entity.Null &&
                    (Bridge.Has<PlayerCharacter>(em, ev.Entity) || Summoner.TryGetSessionBySpiritEntity(ev.Entity, out _)))
                {
                    ev.Change = 0f;
                    ev.OriginalChange = 0f;
                    Bridge.TryWrite(em, evEntity, in ev);
                    continue;
                }

                if (responsibleSpirit == Entity.Null && Summoner.TryGetSessionBySpiritEntity(ev.Entity, out _))
                {
                    ev.Change = 0f;
                    ev.OriginalChange = 0f;
                    Bridge.TryWrite(em, evEntity, in ev);
                    continue;
                }
            }

            if (Summoner.TryGetSessionBySpiritEntity(ev.Entity, out var victimSpiritSession))
            {
                victimSpiritSession.LastCombatTime = now;
                if (Bridge.TryResolveUnitAttacker(em, ev.Source, out Entity spiritAttacker))
                {
                    Reflexes.NotifySpiritHitByEnemy(em, victimSpiritSession, spiritAttacker, now);
                    Guardian.NotifyCombatEngagement(em, world, victimSpiritSession.PlatformId, spiritAttacker, true);
                }

                HandleDamageAgainstSpirit(em, world, evEntity, ev, victimSpiritSession);
                continue;
            }

            if (Bridge.TryResolvePlayer(em, ev.Entity, out var hurtPlayer))
            {
                PlayerLastCombatTimes[hurtPlayer.PlatformId] = now;
                if (Bridge.TryResolveUnitAttacker(em, ev.Source, out Entity playerAttacker))
                    Guardian.NotifyCombatEngagement(em, world, hurtPlayer.PlatformId, playerAttacker, false);
                HandleDamageAgainstPlayer(em, world, evEntity, ev, in hurtPlayer);
                continue;
            }

            if (!hasRootActor)
                continue;

            PlayerLastCombatTimes[attackerPlayer.PlatformId] = now;

            if (responsibleSpirit != Entity.Null && Summoner.TryGetSessionBySpiritEntity(responsibleSpirit, out var spiritSession))
            {
                spiritSession.LastOutgoingHitTime = now;
                Guardian.NotifyCombatEngagement(em, world, attackerPlayer.PlatformId, ev.Entity, true);
                HandleSpiritOutgoingHit(em, world, evEntity, ev, attackerPlayer, spiritSession, now);
                continue;
            }

            Guardian.NotifyCombatEngagement(em, world, attackerPlayer.PlatformId, ev.Entity, false);
            HandlePlayerOutgoingHit(em, world, evEntity, ev, in attackerPlayer);
        }
    }

    // SPIRIT_COMBAT_SCALING
    private static void HandleDamageAgainstSpirit(
        EntityManager em,
        World world,
        Entity evEntity,
        StatChangeEvent ev,
        ActiveSpiritSession session)
    {
        float incoming = MathF.Abs(ev.Change);
        float mitigated = Arsenal.EvaluateIncomingItemMitigation(em, world, session, ev.Source, incoming);
        if (mitigated < incoming - 0.05f)
        {
            ev.Change = -mitigated;
            ev.OriginalChange = -mitigated;
            Bridge.TryWrite(em, evEntity, in ev);
        }
    }

    private static void HandleSpiritOutgoingHit(
        EntityManager em,
        World world,
        Entity evEntity,
        StatChangeEvent ev,
        in PlayerActor owner,
        ActiveSpiritSession session,
        double now)
    {
        var profile = Vault.Instance?.GetOrCreateProfile(owner.PlatformId, owner.CharacterName);
        if (profile == null || session.SlotIndex < 0 || session.SlotIndex >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[session.SlotIndex];
        var gear = session.GearSummary;
        var syn = Blessings.EvaluateSynergies(profile.Pool, Knobs.Instance.MaxPoolSize.Value);
        float prestigeFactor = Formulas.GetSpiritPrestigePowerFactor(spirit.PrestigeStars, spirit.IsShiny, syn.HasFullCircle);

        float baseDmg = MathF.Abs(ev.Change);
        float critChance = Math.Clamp(0.03f + gear.CritChancePercent * 0.01f, 0.03f, 0.45f);

        bool isCrit;
        lock (Rng)
        {
            isCrit = Rng.NextDouble() < critChance;
        }

        float totalMult = 0.90f + 0.10f * prestigeFactor;
        if (isCrit)
            totalMult *= 1.25f + Math.Min(0.45f, gear.CritDamagePercent * 0.01f);

        float itemScaled = Arsenal.EvaluateOutgoingItemEffects(
            em,
            world,
            session,
            owner.CharacterEntity,
            ev.Entity,
            baseDmg * totalMult,
            isCrit,
            now,
            out bool triggerCrushSlow,
            out float ownerBonusHeal);

        if (triggerCrushSlow)
            ApplyBriefChill(em, world, ev.Entity);

        float newDmg = MathF.Max(baseDmg, itemScaled);
        if (newDmg > baseDmg + 0.1f)
        {
            float extra = newDmg - baseDmg;
            ev.Change -= extra;
            ev.OriginalChange -= extra;
            Bridge.TryWrite(em, evEntity, in ev);
        }

        float leechPct = Math.Clamp(gear.LifeLeechPercent * 0.01f, 0f, 0.20f);
        if (leechPct > 0.001f)
            HealEntityClamped(em, session.SpiritEntity, newDmg * leechPct);

        if (ownerBonusHeal > 0.1f)
            HealEntityClamped(em, owner.CharacterEntity, ownerBonusHeal);
    }

    // PLAYER_OUTGOING_BLESSINGS
    private static void HandlePlayerOutgoingHit(
        EntityManager em,
        World world,
        Entity evEntity,
        StatChangeEvent ev,
        in PlayerActor player)
    {
        if (!Summoner.TryGetActiveSession(player.PlatformId, out var session) || session.IsBatPhased)
            return;

        var profile = Vault.Instance?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (profile == null || session.SlotIndex < 0 || session.SlotIndex >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[session.SlotIndex];
        var syn = Blessings.EvaluateSynergies(profile.Pool, Knobs.Instance.MaxPoolSize.Value);

        if (Bridge.TryRead<EntityCategory>(em, ev.Entity, out var resCat) &&
            (resCat.MaterialCategory == MaterialCategory.Wood ||
             resCat.MaterialCategory == MaterialCategory.Mineral ||
             resCat.MaterialCategory == MaterialCategory.MassiveResource ||
             resCat.MaterialCategory == MaterialCategory.Vegetation))
        {
            ProcessPlayerHarvestNodeHit(em, world, evEntity, ev, in player, spirit, syn, resCat.MaterialCategory);
            return;
        }

        float baseDmg = MathF.Abs(ev.Change);
        float bonusPct = syn.HasNobleBlood ? 0.06f : 0f;
        float leechPct = syn.HasUndyingWatch ? 0.03f : 0f;

        bool isSpellHit = IsLikelySpellSource(em, world, ev.Source);
        bool targetIsVBlood = Bridge.Has<VBloodUnit>(em, ev.Entity) || Bridge.Has<VBloodConsumeSource>(em, ev.Entity);
        var targetArch = Bridge.ClassifyArchetype(em, ev.Entity, Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, ev.Entity), world), targetIsVBlood);

        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            int bid = spirit.BlessingIds[b];
            var (p, s) = Blessings.GetScaledValues(bid, (int)MathF.Round(session.GearSummary.TotalGearLevel), spirit.PrestigeStars);

            switch ((BlessingKind)bid)
            {
                case BlessingKind.WarriorWrath when !isSpellHit:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.SorcererFocus when isSpellHit:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.BloodSiphon:
                    leechPct += p * 0.01f;
                    break;
                case BlessingKind.ExecutionerCrit:
                    if (RollPercent(p))
                        bonusPct += (s + (syn.HasBattleTactics ? 8f : 0f)) * 0.01f;
                    break;
                case BlessingKind.VBloodSlayer when targetIsVBlood:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.UndeadBane when targetArch == SpiritArchetype.Undead:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.BeastTamer when targetArch == SpiritArchetype.Beast:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.ShadowStalker when targetArch == SpiritArchetype.Human:
                    bonusPct += p * 0.01f;
                    break;
                case BlessingKind.StormChain:
                    if (RollPercent(p))
                        TriggerStormBounce(em, player.CharacterEntity, session.SpiritEntity, ev.Entity, s);
                    break;
                case BlessingKind.FrostTouch:
                    if (RollPercent(p))
                    {
                        bonusPct += (s / MathF.Max(20f, baseDmg));
                        ApplyBriefChill(em, world, ev.Entity);
                    }
                    break;
            }
        }

        float finalDmg = baseDmg * (1.0f + bonusPct);
        if (finalDmg > baseDmg + 0.1f)
        {
            float extra = finalDmg - baseDmg;
            ev.Change -= extra;
            ev.OriginalChange -= extra;
            Bridge.TryWrite(em, evEntity, in ev);
        }

        if (leechPct > 0.001f)
            HealEntityClamped(em, player.CharacterEntity, finalDmg * leechPct);
    }

    // PLAYER_DEFENSIVE_BLESSINGS
    private static void HandleDamageAgainstPlayer(
        EntityManager em,
        World world,
        Entity evEntity,
        StatChangeEvent ev,
        in PlayerActor player)
    {
        if (Bridge.Exists(em, ev.Source))
        {
            Entity attacker = ev.Source;
            if (Bridge.TryRead<EntityOwner>(em, attacker, out var eo) && Bridge.Exists(em, eo.Owner))
                attacker = eo.Owner;
            Guardian.NotifyCombatEngagement(em, world, player.PlatformId, attacker, false);
        }

        if (!Summoner.TryGetActiveSession(player.PlatformId, out var session) || session.IsBatPhased)
            return;

        var profile = Vault.Instance?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (profile == null || session.SlotIndex < 0 || session.SlotIndex >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[session.SlotIndex];
        string srcName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, ev.Source), world).ToUpperInvariant();

        float reductionPct = 0f;
        float linkSharePct = 0f;

        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            int bid = spirit.BlessingIds[b];
            var (p, _) = Blessings.GetScaledValues(bid, (int)MathF.Round(session.GearSummary.TotalGearLevel), spirit.PrestigeStars);

            switch ((BlessingKind)bid)
            {
                case BlessingKind.IronAegis:
                    reductionPct += p * 0.01f;
                    break;
                case BlessingKind.FlameWard when srcName.Contains("FIRE") || srcName.Contains("IGNITE") || srcName.Contains("BURNING") || srcName.Contains("PYRO"):
                    reductionPct += p * 0.01f;
                    break;
                case BlessingKind.SilverImmunity when srcName.Contains("SILVER"):
                    reductionPct += p * 0.01f;
                    break;
                case BlessingKind.SoulLink:
                    linkSharePct = Math.Max(linkSharePct, p * 0.01f);
                    break;
            }
        }

        reductionPct = Math.Clamp(reductionPct, 0f, 0.55f);
        float incoming = MathF.Abs(ev.Change);
        float mitigated = incoming * (1.0f - reductionPct);

        if (linkSharePct > 0.01f && Bridge.Exists(em, session.SpiritEntity) &&
            Bridge.TryRead<Health>(em, session.SpiritEntity, out var sHp) && !sHp.IsDead && sHp.Value > 25f)
        {
            float shared = MathF.Min(mitigated * linkSharePct, sHp.Value - 10f);
            if (shared > 0.5f)
            {
                mitigated -= shared;
                sHp.Value -= shared;
                Bridge.TryWrite(em, session.SpiritEntity, in sHp);
            }
        }

        if (mitigated < incoming - 0.1f)
        {
            ev.Change = -mitigated;
            ev.OriginalChange = -mitigated;
            Bridge.TryWrite(em, evEntity, in ev);
        }
    }

}
