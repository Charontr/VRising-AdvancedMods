using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Hooks;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Metamorph
{
    // FRAME_STATE
    private struct Boost
    {
        public float Last;
        public float Delta;

        public float Apply(float current, float percent)
        {
            float clean = Delta != 0f && MathF.Abs(current - Last) <= 0.0005f ? current - Delta : current;
            Delta = float.IsFinite(clean) && clean > 0.05f ? clean * Math.Clamp(percent, 0f, 35f) * 0.01f : 0f;
            Last = clean + Delta;
            return Last;
        }
    }

    private sealed class MotionState
    {
        public int BuffSignature;
        public BranchId? Form;
        public double NextFormCheck;
        public BranchId? SkillForm;
        public double NextSkillRefresh;
        public float FormSpeed;
        public float FormCooldown;
        public float MountSpeed;
        public float MountAgility;
        public Boost Speed;
        public Boost Gallop;
        public Boost Walk;
        public Boost Turn;
        public Boost Acceleration;
    }

    private readonly record struct CooldownStamp(double Original, double Scaled, float Duration);

    private sealed class MotionWorld
    {
        public World? World;
        public EntityQuery Players;
        public readonly Dictionary<Entity, MotionState> States = new();
        public readonly Dictionary<Entity, CooldownStamp> Cooldowns = new();
        public double NextPrune;
    }

    private static readonly MotionWorld ServerMotion = new();
    private static readonly MotionWorld ClientMotion = new();

    // PREDICTED_AND_AUTHORITATIVE_MOVEMENT
    public static void TickMovement(EntityManager em, World world)
    {
        bool server = Runtime.IsServerWorld(world);
        var context = server ? ServerMotion : ClientMotion;
        if (context.World != world)
        {
            context.States.Clear();
            context.Cooldowns.Clear();
            context.Players = server ? Runtime.CreateQuery<PlayerCharacter>(em) : Runtime.CreateQuery<LocalCharacter>(em);
            context.World = world;
        }
        if (context.Players.IsEmptyIgnoreFilter) return;
        if (!server) Stations.RefreshLocalSpeedCacheIfNeeded();
        double clock = Runtime.GetServerTime();
        double gameNow = Runtime.ReadGameServerTime(em, world);
        var entities = context.Players.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < entities.Length; i++)
            {
                Entity entity = entities[i];
                if (!Runtime.TryRead<PlayerCharacter>(em, entity, out var pc) ||
                    !Runtime.TryRead<User>(em, pc.UserEntity, out var user) || user.PlatformId == 0)
                    continue;
                if (!server) Stations.SetLocalPlatformId(user.PlatformId);
                if (!context.States.TryGetValue(entity, out var state))
                    context.States[entity] = state = new MotionState();
                int signature = Runtime.ReadBuffSignature(em, entity);
                bool shifted = Runtime.TryRead<Shapeshift>(em, entity, out var shift) && shift.IsShapeshifted;
                if (!shifted)
                    state.Form = null;
                else if (signature != state.BuffSignature || clock >= state.NextFormCheck || state.Form == null)
                {
                    state.Form = TryDetectActiveShapeshiftForm(em, world, entity, out var form) ? form : null;
                    state.BuffSignature = signature;
                    state.NextFormCheck = clock + 0.5;
                }
                bool mounted = Runtime.TryRead<Mounter>(em, entity, out var mounter) && Runtime.Exists(em, mounter.MountEntity);
                if (clock >= state.NextSkillRefresh || state.SkillForm != state.Form)
                {
                    string name = pc.Name.ToString();
                    if (string.IsNullOrWhiteSpace(name)) name = user.CharacterName.ToString();
                    state.SkillForm = state.Form;
                    state.FormSpeed = state.Form is { } branch ? Skill(server, user.PlatformId, name, branch, branch == BranchId.BearForm ? SkillSlot.Third : SkillSlot.First) : 0f;
                    state.FormCooldown = state.Form is { } cooldownBranch ? Skill(server, user.PlatformId, name, cooldownBranch, cooldownBranch == BranchId.WolfForm ? SkillSlot.Second : SkillSlot.Fourth) : 0f;
                    state.MountSpeed = Skill(server, user.PlatformId, name, BranchId.Cavalry, SkillSlot.First);
                    state.MountAgility = Skill(server, user.PlatformId, name, BranchId.Cavalry, SkillSlot.Second);
                    state.NextSkillRefresh = clock + 0.35;
                }
                float speed = mounted ? 0f : state.FormSpeed;
                if (Runtime.TryRead<Movement>(em, entity, out var movement))
                {
                    float next = state.Speed.Apply(movement.Speed._Value, speed);
                    if (MathF.Abs(next - movement.Speed._Value) > 0.0005f)
                    {
                        movement.Speed._Value = next;
                        Runtime.TryWrite(em, entity, in movement);
                    }
                }
                if (Runtime.Has<Mounter>(em, entity))
                {
                    float mountSpeed = mounted ? state.MountSpeed : 0f;
                    float agility = mounted ? state.MountAgility : 0f;
                    SyncMount(em, entity, ref mounter, state, mountSpeed, agility);
                }
                if (state.Form is { } active)
                {
                    float cdr = state.FormCooldown;
                    SyncFormCooldowns(em, world, entity, active, cdr, gameNow, context);
                }
            }
        }
        finally
        {
            if (entities.IsCreated) entities.Dispose();
        }
        if (clock < context.NextPrune) return;
        context.NextPrune = clock + 10;
        var stale = new List<Entity>();
        foreach (var pair in context.States)
            if (!Runtime.Exists(em, pair.Key)) stale.Add(pair.Key);
        foreach (var key in stale) context.States.Remove(key);
        stale.Clear();
        foreach (var pair in context.Cooldowns)
            if (pair.Value.Original < gameNow || !Runtime.Exists(em, pair.Key)) stale.Add(pair.Key);
        foreach (var key in stale) context.Cooldowns.Remove(key);
    }

    private static float Skill(bool server, ulong id, string name, BranchId branch, SkillSlot slot)
    {
        return server ? (float)Store.Instance.GetSkillValue(id, name, branch, slot) : Stations.GetClientFormSkill(branch, slot);
    }

    private static void SyncMount(EntityManager em, Entity entity, ref Mounter mounter, MotionState state, float speed, float agility)
    {
        float gallop = state.Gallop.Apply(mounter.GallopMaxSpeed._Value, speed);
        float walk = state.Walk.Apply(mounter.WalkMaxSpeed, speed);
        float turn = state.Turn.Apply(mounter.TurnRate._Value, agility);
        float acceleration = state.Acceleration.Apply(mounter.Acceleration._Value, agility * 0.75f);
        if (MathF.Abs(gallop - mounter.GallopMaxSpeed._Value) <= 0.0005f &&
            MathF.Abs(walk - mounter.WalkMaxSpeed) <= 0.0005f &&
            MathF.Abs(turn - mounter.TurnRate._Value) <= 0.0005f &&
            MathF.Abs(acceleration - mounter.Acceleration._Value) <= 0.0005f) return;
        mounter.GallopMaxSpeed._Value = gallop;
        mounter.WalkMaxSpeed = walk;
        mounter.TurnRate._Value = turn;
        mounter.Acceleration._Value = acceleration;
        Runtime.TryWrite(em, entity, in mounter);
    }

    // IDEMPOTENT_COOLDOWN_REPLICATION
    private static void SyncFormCooldowns(EntityManager em, World world, Entity entity, BranchId form, float percent, double now, MotionWorld context)
    {
        if (percent <= 0.01f || !Runtime.Has<AbilityGroupSlotBuffer>(em, entity)) return;
        var slots = em.GetBuffer<AbilityGroupSlotBuffer>(entity);
        for (int i = 0; i < slots.Length; i++)
        {
            if (!Runtime.TryRead<AbilityGroupSlot>(em, slots[i].GroupSlotEntity._Entity, out var slot)) continue;
            Entity group = slot.StateEntity._Entity;
            if (!Runtime.TryRead<PrefabGUID>(em, group, out var guid) ||
                !Branches.TryMapShapeshiftToken(Resolver.ResolvePrefabName(guid, world), out var mapped) || mapped != form)
                continue;
            ScaleFormCooldown(em, group, percent, now, context);
        }
    }

    private static void ScaleFormCooldown(EntityManager em, Entity group, float percent, double now, MotionWorld context)
    {
        if (!Runtime.TryRead<AbilityCooldownState>(em, group, out var cd) || cd.CooldownEndTime <= now + 0.05) return;
        double original = cd.CooldownEndTime;
        if (context.Cooldowns.TryGetValue(group, out var stamp))
        {
            if (Math.Abs(original - stamp.Scaled) <= 0.025) return;
            if (Math.Abs(original - stamp.Original) <= 0.025)
            {
                cd.CooldownEndTime = stamp.Scaled;
                cd.CurrentCooldown = stamp.Duration;
                Runtime.TryWrite(em, group, in cd);
                return;
            }
        }
        float duration = cd.CurrentCooldown;
        if (duration <= 0.05f || duration > 300f) return;
        float factor = 1f - Math.Clamp(percent, 0f, 35f) * 0.01f;
        if (Runtime.TryRead<AbilityCooldownData>(em, group, out var data) && data.Cooldown._Value > 0.05f &&
            duration <= data.Cooldown._Value * (factor + 0.005f))
        {
            context.Cooldowns[group] = new CooldownStamp(original, original, duration);
            return;
        }
        cd.CooldownEndTime = Math.Max(now + 0.05, original - duration * (1f - factor));
        cd.CurrentCooldown = MathF.Max(0.05f, duration * factor);
        if (Runtime.TryWrite(em, group, in cd))
            context.Cooldowns[group] = new CooldownStamp(original, cd.CooldownEndTime, cd.CurrentCooldown);
    }

    public static void RefreshPlayerMovement(EntityManager em, World world, Entity entity)
    {
        var context = Runtime.IsServerWorld(world) ? ServerMotion : ClientMotion;
        if (context.States.TryGetValue(entity, out var state))
            state.NextSkillRefresh = 0;
        TickMovement(em, world);
    }

    private static void ResetMotion()
    {
        ServerMotion.World = null;
        ClientMotion.World = null;
        ServerMotion.States.Clear();
        ClientMotion.States.Clear();
        ServerMotion.Cooldowns.Clear();
        ClientMotion.Cooldowns.Clear();
    }
}
