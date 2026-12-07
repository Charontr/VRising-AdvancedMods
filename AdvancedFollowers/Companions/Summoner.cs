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

public sealed class ActiveSpiritSession
{
    public ulong PlatformId { get; init; }
    public string CharacterName { get; set; } = string.Empty;
    public Entity OwnerCharacter { get; set; }
    public Entity SpiritEntity { get; set; }
    public string SpiritId { get; init; } = string.Empty;
    public int SlotIndex { get; set; }
    public int PrefabGuid { get; init; }
    public bool IsVBlood { get; init; }
    public Entity RescueBuff { get; set; }
    public double RescueStartedAt { get; set; } = -1;
    public bool RescueCompleted { get; set; }

    public float BaseMaxHealth { get; set; } = 120f;
    public float BasePhysPower { get; set; } = 18f;
    public float BaseSpellPower { get; set; } = 18f;
    public float BaseWalkSpeed { get; set; } = 3.2f;
    public float BaseRunSpeed { get; set; } = 6.0f;
    public float BaseCircleSpeed { get; set; } = 4.2f;
    public float BaseAttackSpeed { get; set; } = 1.0f;

    public double LastCombatTime { get; set; }
    public double LastOutgoingHitTime { get; set; }
    public double LastEngageStartTime { get; set; }
    public double LastHostileScanTime { get; set; }
    public float3 LastRecordedPos { get; set; }
    public Entity FocusTarget { get; set; }
    public Entity CombatTarget { get; set; }
    public string FocusTargetName { get; set; } = string.Empty;
    public CombatStance? AppliedStance { get; set; }
    public double SpawnedAtServerTime { get; set; }

    public bool IsBatPhased { get; set; }
    public float SavedHpRatio { get; set; } = 1.0f;
    public float GearMoveSpeedBonusPct { get; set; }
    public HudGearSummaryView GearSummary { get; set; } = new();
}

public sealed class PendingSpawnTicket
{
    public PlayerActor Owner { get; init; }
    public string SpiritId { get; init; } = string.Empty;
    public int SlotIndex { get; init; }
    public int PrefabGuid { get; init; }
    public float InitialHpRatio { get; init; } = 1.0f;
    public bool Silent { get; init; }
    public double CreatedAtServerTime { get; init; }
    public Entity SpawnedEntity { get; set; }
}

public static partial class Summoner
{
    // CONSTANTS
    public const int PlayerFactionGuidHash = 1106458752;
    private const int MonsterFakePosGuidHash = 1529452061;
    private const int PveCombatBuffHash = 581443919;
    private const double PostSpawnBindDelaySeconds = 0.22;

    // STATE
    private static readonly ConcurrentDictionary<int, PendingSpawnTicket> PendingTickets = new();
    private static readonly ConcurrentDictionary<ulong, PendingSpawnTicket> PendingBindings = new();
    private static readonly ConcurrentDictionary<ulong, ActiveSpiritSession> ActiveByPlayer = new();
    private static readonly ConcurrentDictionary<long, ulong> EntityToPlatformId = new();
    private static int _ticketCounter = 100;
    private static World? _sweepWorld;
    private static EntityQuery _lifeHealthQuery;
    private static EntityQuery _playerQuery;
    private static bool _sweepQueriesReady;
    private static int _startupSweepCount;
    private static double _lastStartupSweepTime;

    public static ICollection<ActiveSpiritSession> AllActiveSessions => ActiveByPlayer.Values;
    public static bool HasActiveSessions => !ActiveByPlayer.IsEmpty;
    public static bool HasPendingBindings => !PendingBindings.IsEmpty;

    public static long PackEntity(Entity e)
    {
        return ((long)e.Index << 32) | (uint)e.Version;
    }

    // QUERIES
    public static bool HasPendingSpirit(ulong owner, string spiritId)
    {
        if (PendingBindings.TryGetValue(owner, out var binding) && binding.SpiritId == spiritId) return true;
        foreach (var ticket in PendingTickets.Values)
            if (ticket.Owner.PlatformId == owner && ticket.SpiritId == spiritId) return true;
        return false;
    }

    public static bool TryGetActiveSession(ulong platformId, out ActiveSpiritSession session)
    {
        return ActiveByPlayer.TryGetValue(platformId, out session!);
    }

    public static bool TryGetSessionBySpiritEntity(Entity entity, out ActiveSpiritSession session)
    {
        session = null!;
        if (entity == Entity.Null)
            return false;

        if (!EntityToPlatformId.TryGetValue(PackEntity(entity), out ulong pid))
            return false;

        return ActiveByPlayer.TryGetValue(pid, out session!) && session.SpiritEntity == entity;
    }

    public static bool TryGetSpiritOwner(Entity entity, out Entity ownerChar, out ulong platformId)
    {
        if (TryGetSessionBySpiritEntity(entity, out var s))
        {
            ownerChar = s.OwnerCharacter;
            platformId = s.PlatformId;
            return true;
        }

        ownerChar = Entity.Null;
        platformId = 0;
        return false;
    }

    // TOGGLE_AND_SUMMON
    public static void ToggleSelectedOrActive(EntityManager em, World world, in PlayerActor player)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return;

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        Vault.NormalizeSlots(profile);

        if (profile.Pool.Count == 0)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgPoolEmpty);
            return;
        }

        profile.SummonCooldownUntilUnixMs = 0;

        if (CancelPendingForPlayer(em, player.PlatformId, player.CharacterEntity))
        {
            profile.ActiveSlotIndex = -1;
            vault.MarkDirty();
            vault.WriteHudSnapshot(profile, 0f, 0f, false, string.Empty, player.CharacterEntity);
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgDismissed, Phrases.HudBarTitle));
            return;
        }

        if (ActiveByPlayer.TryGetValue(player.PlatformId, out var current) && (!current.IsBatPhased || Bridge.Exists(em, current.SpiritEntity)))
        {
            DismissActiveSpirit(em, world, in player, false);
            return;
        }

        TrySummonSlot(em, world, in player, profile.SelectedSlotIndex, 1.0f, false);
    }

    public static bool TrySummonSlot(
        EntityManager em,
        World world,
        in PlayerActor player,
        int slotIndex,
        float initialHpRatio = 1.0f,
        bool silent = false)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return false;

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        Vault.NormalizeSlots(profile);

        if (profile.Pool.Count == 0)
        {
            if (!silent)
                Bridge.SendChat(em, player.UserComponent, Phrases.MsgPoolEmpty);
            return false;
        }

        if (slotIndex < 0 || slotIndex >= profile.Pool.Count)
        {
            if (!silent)
                Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgInvalidSlot, profile.Pool.Count, Knobs.Instance.MaxPoolSize.Value));
            return false;
        }

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        profile.SummonCooldownUntilUnixMs = 0;

        double nowServer = Bridge.GetServerTime(world);
        PruneStaleTickets(nowServer);

        if (PendingBindings.ContainsKey(player.PlatformId) || HasInFlightTicketForPlayer(player.PlatformId))
            return false;

        var spirit = profile.Pool[slotIndex];
        if (!Cargo.CanSummon(spirit))
        {
            if (!silent) Bridge.SendChat(em, player.UserComponent, Locale.Get("Bu ruh görevde. Çağırmadan önce görevini bitir."));
            return false;
        }
        if (ActiveByPlayer.TryGetValue(player.PlatformId, out var existing))
        {
            if (existing.SpiritId == spirit.Id && Bridge.Exists(em, existing.SpiritEntity) && !existing.IsBatPhased)
            {
                DismissActiveSpirit(em, world, in player, silent);
                return true;
            }

            DismissActiveSpirit(em, world, in player, true);
        }

        int remSec = spirit.GetRemainingCooldownSeconds(nowMs);
        if (remSec > 0)
        {
            if (!silent)
                Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgOnCooldown, spirit.DisplayName, remSec));
            return false;
        }

        if (!Bridge.TryReadPosition(em, player.CharacterEntity, out float3 playerPos))
            return false;

        var spawnerSys = world.GetExistingSystemManaged(Il2CppType.Of<UnitSpawnerUpdateSystem>())?.TryCast<UnitSpawnerUpdateSystem>();
        if (spawnerSys == null)
            return false;

        float3 spawnPos = playerPos + new float3(2.65f, 0f, -2.05f);
        var prefabGuid = new PrefabGUID(spirit.PrefabGuid);
        profile.SelectedSlotIndex = slotIndex;
        vault.MarkDirty();

        var ticket = new PendingSpawnTicket
        {
            Owner = player,
            SpiritId = spirit.Id,
            SlotIndex = slotIndex,
            PrefabGuid = spirit.PrefabGuid,
            InitialHpRatio = math.clamp(initialHpRatio, 0.15f, 1.0f),
            Silent = silent,
            CreatedAtServerTime = nowServer
        };

        int ticketKey = 840000 + ((++_ticketCounter) % 45000);
        PendingTickets[ticketKey] = ticket;
        spawnerSys.SpawnUnit(Entity.Null, prefabGuid, spawnPos, 1, 0f, 0.25f, ticketKey);
        return true;
    }

    private static bool HasInFlightTicketForPlayer(ulong platformId)
    {
        foreach (var kv in PendingTickets)
        {
            if (kv.Value.Owner.PlatformId == platformId)
                return true;
        }

        return false;
    }

    private static void PruneStaleTickets(double nowServer)
    {
        foreach (var kv in PendingTickets)
        {
            if (nowServer - kv.Value.CreatedAtServerTime > 3.0)
                PendingTickets.TryRemove(kv.Key, out _);
        }
    }

    private static bool CancelPendingForPlayer(EntityManager em, ulong platformId, Entity ownerChar)
    {
        bool cancelled = false;
        foreach (var kv in PendingTickets)
        {
            if (kv.Value.Owner.PlatformId == platformId && PendingTickets.TryRemove(kv.Key, out _))
                cancelled = true;
        }

        if (PendingBindings.TryRemove(platformId, out var pending))
        {
            HideAndDestroySpiritEntity(em, ownerChar, pending.SpawnedEntity);
            cancelled = true;
        }

        return cancelled;
    }

    public static void HideAndDestroySpiritEntity(EntityManager em, Entity ownerChar, Entity spiritEntity)
    {
        if (spiritEntity == Entity.Null)
            return;

        if (ownerChar != Entity.Null && Bridge.Exists(em, ownerChar))
        {
            PurgeAlliedInverseAggro(em, ownerChar, spiritEntity, false, 0UL, 0.0);
            Bridge.DetachFollowerFromOwner(em, ownerChar, spiritEntity);
        }
        else if (Bridge.TryRead<Follower>(em, spiritEntity, out var fol) && Bridge.Exists(em, fol.Followed._Value))
        {
            PurgeAlliedInverseAggro(em, fol.Followed._Value, spiritEntity, false, 0UL, 0.0);
            Bridge.DetachFollowerFromOwner(em, fol.Followed._Value, spiritEntity);
        }

        Guardian.ClearSpiritAggroBuffer(em, spiritEntity);

        if (!Bridge.Exists(em, spiritEntity))
            return;

        if (Bridge.TryReadPosition(em, spiritEntity, out float3 curPos))
            Bridge.WritePosition(em, spiritEntity, new float3(curPos.x, -2000f, curPos.z));
        else
            Bridge.WritePosition(em, spiritEntity, new float3(0f, -2000f, 0f));

        DestroyUtility.Destroy(em, spiritEntity, DestroyDebugReason.TryRemoveBuff);
    }
}
