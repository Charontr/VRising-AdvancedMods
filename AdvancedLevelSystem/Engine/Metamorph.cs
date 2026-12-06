using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static partial class Metamorph
{
    // STATE
    private sealed class TraverseTracker
    {
        public float3 LastPos;
        public bool HasPos;
        public double FormMeters;
        public double MountMeters;
        public double LastBearHitXpTime;
        public BranchId? ActiveForm;
    }

    private static readonly Dictionary<ulong, TraverseTracker> PlayerTrackers = new();
    private static EntityQuery _playerQuery;
    private static EntityQuery _unitQuery;
    private static World? _queryWorld;
    private static bool _queriesReady;
    private static double _lastTickTime;

    private static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    // SERVER_HEARTBEAT
    public static void TickShapeshiftAndCavalry(EntityManager em, World world)
    {
        double now = Runtime.GetServerTime(world);
        if (now <= 0.0 || now - _lastTickTime < 1.25)
            return;

        float dt = _lastTickTime > 0.0 ? (float)Math.Clamp(now - _lastTickTime, 0.1, 2.5) : 1.25f;
        _lastTickTime = now;

        EnsureQueries(em, world);
        if (_playerQuery.IsEmptyIgnoreFilter)
            return;

        var players = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity pEnt = players[i];
                if (!Resolver.TryBuildResolvedPlayer(em, world, pEnt, out var player) || !player.UserData.IsConnected)
                    continue;

                if (!Runtime.TryReadPosition(em, pEnt, out float3 curPos))
                    continue;

                if (!PlayerTrackers.TryGetValue(player.PlatformId, out var tr))
                {
                    tr = new TraverseTracker { LastPos = curPos, HasPos = true };
                    PlayerTrackers[player.PlatformId] = tr;
                }

                float moved = tr.HasPos ? math.distance(tr.LastPos.xz, curPos.xz) : 0f;
                if (moved > 65f)
                    moved = 0f;

                tr.LastPos = curPos;
                tr.HasPos = true;

                bool isMounted = TickMountMastery(em, in player, tr, moved, dt);
                if (!isMounted)
                    TickShapeshiftMastery(em, world, in player, tr, curPos, moved);
                else
                    tr.ActiveForm = null;
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }
    }

    // SHAPESHIFT_FORMS
    private static void TickShapeshiftMastery(EntityManager em, World world, in ResolvedPlayer player, TraverseTracker tr, float3 curPos, float moved)
    {
        if (!TryDetectActiveShapeshiftForm(em, world, player.CharacterEntity, out var formBranch))
        {
            tr.ActiveForm = null;
            return;
        }

        var (s1, s2, s3, s4, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, formBranch);
        tr.ActiveForm = formBranch;

        double masteryPct = formBranch switch
        {
            BranchId.WolfForm => s4,
            BranchId.RatForm => s3,
            BranchId.BatForm => s2,
            _ => 0.0
        };

        bool nearEnemy = formBranch == BranchId.RatForm && HasNearbyHostile(em, player.CharacterEntity, curPos, 17f);
        double stepMeters = moved >= 1.0f ? moved : (nearEnemy ? 2.4 : 0.0);
        if (nearEnemy && moved >= 0.5f)
            stepMeters *= 1.35;

        if (stepMeters <= 0.05)
            return;

        tr.FormMeters += stepMeters;
        double threshold = formBranch == BranchId.BatForm ? 42.0 : formBranch == BranchId.RatForm ? 18.0 : 28.0;
        if (tr.FormMeters < threshold)
            return;

        int chunks = (int)(tr.FormMeters / threshold);
        tr.FormMeters -= chunks * threshold;

        double baseXp = (formBranch == BranchId.RatForm && nearEnemy ? 13.5 : 11.0) * (1.0 + masteryPct * 0.01) * chunks;
        string tag = formBranch == BranchId.RatForm && nearEnemy ? Texts.TagStealth : string.Empty;
        var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, formBranch, baseXp, chunks);
        Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, outcome, false, tag);
    }

    public static bool TryDetectActiveShapeshiftForm(EntityManager em, World world, Entity playerChar, out BranchId formBranch)
    {
        formBranch = default;
        try
        {
            if (Runtime.TryRead<Shapeshift>(em, playerChar, out var shift) && !shift.IsShapeshifted)
                return false;
            if (Runtime.Has<BuffBuffer>(em, playerChar))
            {
                var buffs = em.GetBuffer<BuffBuffer>(playerChar);
                for (int i = 0; i < buffs.Length; i++)
                    if (Branches.TryMapShapeshiftToken(Resolver.ResolvePrefabName(buffs[i].PrefabGuid, world), out formBranch))
                        return true;
            }
            if (shift.IsShapeshifted && Runtime.Has<AbilityGroupSlotBuffer>(em, playerChar))
            {
                var slots = em.GetBuffer<AbilityGroupSlotBuffer>(playerChar);
                for (int i = 0; i < slots.Length; i++)
                    if (Runtime.TryRead<AbilityGroupSlot>(em, slots[i].GroupSlotEntity._Entity, out var slot) &&
                        Runtime.TryRead<Stunlock.Core.PrefabGUID>(em, slot.StateEntity._Entity, out var guid) &&
                        Branches.TryMapShapeshiftToken(Resolver.ResolvePrefabName(guid, world), out formBranch))
                        return true;
            }
        }
        catch
        {
        }

        return false;
    }

    // ABILITY_COOLDOWN_AND_BEAR_COMBAT
    public static void ApplyShapeshiftCooldownAndXp(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity abilityGroupEntity,
        string abilityName,
        string groupName)
    {
        if (!Branches.TryMapShapeshiftToken($"{abilityName}|{groupName}", out var formBranch))
            return;

        var cdSlot = formBranch == BranchId.WolfForm ? SkillSlot.Second : SkillSlot.Fourth;
        double cdTrimPct = Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, formBranch, cdSlot);

        if (cdTrimPct > 0.05 && abilityGroupEntity != Entity.Null)
            ScaleFormCooldown(em, abilityGroupEntity, (float)cdTrimPct, Runtime.ReadGameServerTime(em, world), ServerMotion);

        if (PlayerTrackers.TryGetValue(player.PlatformId, out var tr))
            tr.FormMeters += 4.0;
    }

    public static bool TryProcessBearFormHit(
        EntityManager em,
        World world,
        Entity eventEntity,
        StatChangeEvent ev,
        in ResolvedPlayer player,
        string abilityName,
        string groupName,
        bool isDoT)
    {
        if (!Branches.TryMapShapeshiftToken($"{abilityName}|{groupName}", out var formBranch) || formBranch != BranchId.BearForm)
            return false;

        double bonusDmg = Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, BranchId.BearForm, SkillSlot.Second);
        if (!isDoT && bonusDmg > 0.01)
        {
            ev.Change -= (float)bonusDmg;
            ev.OriginalChange -= (float)bonusDmg;
            Runtime.TryWrite(em, eventEntity, in ev);
        }

        double now = Runtime.GetServerTime(world);
        if (!PlayerTrackers.TryGetValue(player.PlatformId, out var tr))
        {
            tr = new TraverseTracker();
            PlayerTrackers[player.PlatformId] = tr;
        }

        if (!isDoT && now - tr.LastBearHitXpTime >= 1.25)
        {
            tr.LastBearHitXpTime = now;
            var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, BranchId.BearForm, 8.5, 1);
            Rewards.NotifyXpAndLevels(em, in player, ev.Entity, outcome, false);
        }

        return true;
    }

    private static bool HasNearbyHostile(EntityManager em, Entity playerChar, float3 pos, float radius)
    {
        if (_unitQuery.IsEmptyIgnoreFilter || !Runtime.TryRead<Team>(em, playerChar, out var pTeam))
            return false;

        float rSq = radius * radius;
        var units = _unitQuery.ToEntityArray(Allocator.Temp);
        var translations = _unitQuery.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int len = Math.Min(units.Length, translations.Length);
            for (int i = 0; i < len; i++)
            {
                float3 uPos = translations[i].Value;
                float dx = uPos.x - pos.x;
                if (dx > radius || dx < -radius)
                    continue;

                float dz = uPos.z - pos.z;
                if (dz > radius || dz < -radius)
                    continue;

                if (dx * dx + dz * dz > rSq)
                    continue;

                Entity u = units[i];
                if (u == playerChar || Runtime.Has<Dead>(em, u))
                    continue;
                if (Runtime.TryRead<Team>(em, u, out var uTeam) && Team.IsAllies(pTeam, uTeam))
                    continue;

                return true;
            }
        }
        finally
        {
            if (units.IsCreated)
                units.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }

        return false;
    }

    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queriesReady && _queryWorld == world)
            return;

        _playerQuery = Runtime.CreateQuery<PlayerCharacter>(em);
        _unitQuery = Runtime.CreateUnitQuery(em);
        _queryWorld = world;
        _queriesReady = true;
    }

    public static void Reset()
    {
        PlayerTrackers.Clear();
        ResetMotion();
        _queryWorld = null;
        _queriesReady = false;
        _lastTickTime = 0.0;
    }
}
