using System;
using System.Collections.Concurrent;
using AdvancedFollowers.Roster;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Reflexes
{
    // RANGED_ARCHETYPE_TOKENS
    private static readonly ConcurrentDictionary<int, bool> RangedPrefabCache = new();
    private static readonly string[] RangedUnitTokens =
    {
        "ARCHER", "CROSSBOW", "LONGBOW", "BOWMAN", "SNIPER", "DEADEYE",
        "RIFLE", "MUSKET", "PISTOL", "GUNNER", "MAGE", "WIZARD",
        "PRIEST", "SCHOLAR", "CLERIC", "NUN", "LIGHTWEAVER", "PYROMANCER",
        "FROSTWEAVER", "ICERANGER", "WITCH", "WARLOCK", "NECROMANCER", "ALCHEMIST",
        "BISHOP", "SUCCUBUS", "HARPY", "SPITTER", "POACHER", "ELEMENTALIST",
        "ARCANIST", "ILLUSIONIST", "JADE", "CHRISTINA", "MAJA", "AZARIEL",
        "VOLTATIA", "ZIVA", "MAIRWYN", "POLORA", "KEELY", "MEREDITH"
    };

    // KITING_LOOP
    private static void TickRangedKitePositioning(
        EntityManager em,
        World world,
        ActiveSpiritSession session,
        ReflexBrain brain,
        double now,
        float dt)
    {
        if (now - session.LastCombatTime > 2.4 || !IsRangedOrCasterSpirit(world, session))
            return;

        var profile = Vault.Instance?.GetOrCreateProfile(session.PlatformId, session.CharacterName);
        if (profile != null && profile.Stance == CombatStance.Passive)
            return;

        if (Bridge.TryRead<AbilityBar_Shared>(em, session.SpiritEntity, out var castBar) && castBar.SyncedIsCasting)
        {
            brain.KiteEndTime = 0.0;
            return;
        }

        if (now < brain.KiteEndTime)
        {
            ApplyActiveKiteStep(em, session, brain, now, dt);
            return;
        }

        if (now < brain.NextKiteReadyTime || now < brain.NextKiteProbeTime)
            return;

        brain.NextKiteProbeTime = now + 0.18;

        if (!Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos) ||
            !Bridge.TryReadPosition(em, session.OwnerCharacter, out float3 oPos))
        {
            return;
        }

        if (!TryFindClosestCloseQuarterThreat(em, session, sPos, out float3 threatPos, out float threatDist))
            return;

        float2 away2 = sPos.xz - threatPos.xz;
        float3 awayDir = math.lengthsq(away2) > 0.02f
            ? math.normalize(new float3(away2.x, 0f, away2.y))
            : new float3(brain.KiteSide, 0f, 0f);

        brain.KiteSide = -brain.KiteSide;
        float angle = 0.36f * brain.KiteSide;
        float c = math.cos(angle);
        float s = math.sin(angle);
        float3 angled = math.normalize(new float3(awayDir.x * c - awayDir.z * s, 0f, awayDir.x * s + awayDir.z * c));

        if (math.distance(sPos.xz, oPos.xz) > 13.5f)
        {
            float2 toOwner2 = oPos.xz - sPos.xz;
            if (math.lengthsq(toOwner2) > 0.1f)
            {
                float3 ownerBias = math.normalize(new float3(toOwner2.x, 0f, toOwner2.y));
                angled = math.normalize(angled * 0.68f + ownerBias * 0.32f);
            }
        }

        bool agile = (session.GearSummary.EffectFlags & SpiritGearEffects.AgileStep) != 0;
        float urgency = threatDist < 2.6f ? 1.12f : 1.0f;
        brain.KiteDirection = angled;
        brain.KiteSpeed = (agile ? 6.6f : 5.9f) * urgency;
        brain.KiteStartTime = now;
        brain.KiteEndTime = now + (threatDist < 2.6f ? 0.42 : 0.34);

        double jitter;
        lock (Rng) jitter = Rng.NextDouble() * 0.45;
        brain.NextKiteReadyTime = now + (agile ? 1.30 : 1.55) + jitter;
    }

    private static void ApplyActiveKiteStep(
        EntityManager em,
        ActiveSpiritSession session,
        ReflexBrain brain,
        double now,
        float dt)
    {
        double span = Math.Max(0.10, brain.KiteEndTime - brain.KiteStartTime);
        float t = (float)Math.Clamp((now - brain.KiteStartTime) / span, 0.0, 1.0);
        float curve = 1.20f - t * 0.55f;
        float3 moveVel = brain.KiteDirection * (brain.KiteSpeed * curve);

        if (Bridge.TryRead<Velocity>(em, session.SpiritEntity, out var vel))
        {
            vel.Value = new float3(moveVel.x, vel.Value.y, moveVel.z);
            Bridge.TryWrite(em, session.SpiritEntity, in vel);
        }

        if (Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos) &&
            Bridge.TryReadPosition(em, session.OwnerCharacter, out float3 oPos) &&
            math.distance(sPos.xz, oPos.xz) < 22f)
        {
            float3 next = sPos + new float3(moveVel.x, 0f, moveVel.z) * (dt * 0.52f);
            Bridge.WritePosition(em, session.SpiritEntity, next);
        }
    }

    private static bool TryFindClosestCloseQuarterThreat(
        EntityManager em,
        ActiveSpiritSession session,
        float3 spiritPos,
        out float3 closestPos,
        out float closestDist)
    {
        closestPos = float3.zero;
        closestDist = 99f;
        const float kiteTriggerRange = 4.35f;

        Bridge.TryRead<Team>(em, session.SpiritEntity, out var sTeam);

        EvaluateThreatCandidate(em, session.FocusTarget, session, spiritPos, sTeam, kiteTriggerRange, ref closestPos, ref closestDist);
        EvaluateThreatCandidate(em, session.CombatTarget, session, spiritPos, sTeam, kiteTriggerRange, ref closestPos, ref closestDist);

        if (Bridge.TryRead<AggroConsumer>(em, session.SpiritEntity, out var consumer))
            EvaluateThreatCandidate(em, consumer.AggroTarget._Entity, session, spiritPos, sTeam, kiteTriggerRange, ref closestPos, ref closestDist);

        try
        {
            if (Bridge.Has<AggroBuffer>(em, session.SpiritEntity))
            {
                var buf = em.GetBuffer<AggroBuffer>(session.SpiritEntity);
                for (int i = 0; i < buf.Length; i++)
                    EvaluateThreatCandidate(em, buf[i].Entity, session, spiritPos, sTeam, kiteTriggerRange, ref closestPos, ref closestDist);
            }
        }
        catch
        {
        }

        return closestDist <= kiteTriggerRange;
    }

    private static void EvaluateThreatCandidate(
        EntityManager em,
        Entity candidate,
        ActiveSpiritSession session,
        float3 spiritPos,
        Team spiritTeam,
        float maxDist,
        ref float3 bestPos,
        ref float bestDist)
    {
        if (candidate == Entity.Null || candidate == session.OwnerCharacter || candidate == session.SpiritEntity || !Bridge.Exists(em, candidate))
            return;

        if (!Bridge.TryRead<Health>(em, candidate, out var hp) || hp.IsDead)
            return;

        if (Bridge.TryRead<Team>(em, candidate, out var cTeam) && Team.IsAllies(spiritTeam, cTeam))
            return;

        if (!Bridge.TryReadPosition(em, candidate, out float3 cPos))
            return;

        float d = math.distance(spiritPos.xz, cPos.xz);
        if (d >= 0.20f && d <= maxDist && d < bestDist)
        {
            bestDist = d;
            bestPos = cPos;
        }
    }

    private static bool IsRangedOrCasterSpirit(World world, ActiveSpiritSession session)
    {
        if ((session.GearSummary.EffectFlags & SpiritGearEffects.LongshotPrecision) != 0)
            return true;

        if (session.BaseSpellPower > session.BasePhysPower * 1.18f)
            return true;

        if (session.PrefabGuid == 0)
            return false;

        if (RangedPrefabCache.TryGetValue(session.PrefabGuid, out bool cached))
            return cached;

        string name = Bridge.ResolvePrefabName(new PrefabGUID(session.PrefabGuid), world);
        if (string.IsNullOrEmpty(name))
            return false;

        string u = name.ToUpperInvariant();
        bool match = false;
        for (int i = 0; i < RangedUnitTokens.Length; i++)
        {
            if (u.Contains(RangedUnitTokens[i], StringComparison.Ordinal))
            {
                match = true;
                break;
            }
        }

        RangedPrefabCache[session.PrefabGuid] = match;
        return match;
    }
}
