using System;
using AdvancedFollowers.Interceptors;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Expeditions
{
    // STATE
    private static readonly Random Rng = new();
    private static EntityQuery _playerQuery;
    private static World? _queryWorld;
    private static bool _queryReady;
    private static double _lastDutyTickTime;

    // PERIODIC_DUTY_TICK
    public static void TickAllDuties(EntityManager em, World world)
    {
        double nowServer = Bridge.GetServerTime(world);
        if (nowServer - _lastDutyTickTime < 1.5)
            return;

        _lastDutyTickTime = nowServer;
        var vault = Vault.Instance;
        if (vault == null)
            return;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        bool anyChanged = false;

        foreach (var profile in vault.AllProfiles)
        {
            bool profileUpdated = false;
            PlayerActor onlinePlayer = default;
            bool resolvedOnline = false;

            for (int i = 0; i < profile.Pool.Count; i++)
            {
                var sp = profile.Pool[i];
                if (i == profile.ActiveSlotIndex)
                {
                    if (sp.Duty != SpiritDutyKind.None)
                    {
                        sp.Duty = SpiritDutyKind.None;
                        sp.DutyStartedUnixMs = 0;
                        profileUpdated = true;
                    }
                    continue;
                }

                if (sp.Duty == SpiritDutyKind.None)
                    continue;

                if (sp.DutyStartedUnixMs <= 0)
                {
                    sp.DutyStartedUnixMs = nowMs;
                    profileUpdated = true;
                    continue;
                }

                long elapsed = nowMs - sp.DutyStartedUnixMs;
                if (elapsed >= Duties.ExpeditionCycleMs)
                {
                    int cycles = (int)Math.Min(12L, elapsed / Duties.ExpeditionCycleMs);
                    sp.DutyStartedUnixMs += cycles * Duties.ExpeditionCycleMs;
                    if (nowMs - sp.DutyStartedUnixMs > Duties.ExpeditionCycleMs)
                        sp.DutyStartedUnixMs = nowMs;

                    if (sp.Duty == SpiritDutyKind.CastleWork)
                    {
                        double castleXp = (12.0 + sp.Level * 0.8) * cycles;
                        GrantSilentOrOnlineXp(em, world, profile, sp, castleXp, ref onlinePlayer, ref resolvedOnline);
                    }
                    else
                    {
                        sp.PendingDutyBags = Math.Min(12, sp.PendingDutyBags + cycles);
                        double expXp = (20.0 + sp.Level * 1.4) * cycles;
                        GrantSilentOrOnlineXp(em, world, profile, sp, expXp, ref onlinePlayer, ref resolvedOnline);
                    }

                    profileUpdated = true;
                }

                if (sp.PendingDutyBags > 0 && sp.Duty != SpiritDutyKind.CastleWork)
                {
                    if (!resolvedOnline)
                    {
                        TryResolveConnectedPlayer(em, world, profile.PlatformId, out onlinePlayer);
                        resolvedOnline = true;
                    }

                    if (onlinePlayer.CharacterEntity != Entity.Null && onlinePlayer.UserComponent.IsConnected)
                    {
                        DeliverPendingExpeditionLoot(em, world, in onlinePlayer, sp, sp.Duty);
                        profileUpdated = true;
                    }
                }
            }

            if (profileUpdated)
            {
                anyChanged = true;
                vault.MarkDirty();
                if (resolvedOnline && onlinePlayer.CharacterEntity != Entity.Null)
                    SyncProfileHud(em, profile, onlinePlayer.CharacterEntity);
                else
                    SyncProfileHud(em, profile, Entity.Null);
            }
        }

        Nexus.SyncFollowerCrossState(vault, anyChanged);
    }

    // SUMMON_PREPARATION
    public static void PrepareSpiritForSummon(EntityManager em, World world, in PlayerActor player, PlayerSoulProfile profile, SpiritRecord spirit)
    {
        if (spirit.PendingDutyBags > 0 && spirit.Duty is not SpiritDutyKind.None and not SpiritDutyKind.CastleWork)
            DeliverPendingExpeditionLoot(em, world, in player, spirit, spirit.Duty);

        if (spirit.Duty != SpiritDutyKind.None)
        {
            spirit.Duty = SpiritDutyKind.None;
            spirit.DutyStartedUnixMs = 0;
            Vault.Instance?.MarkDirty();
            if (Vault.Instance != null)
                Nexus.SyncFollowerCrossState(Vault.Instance, true);
        }
    }

    // DUTY_ASSIGNMENT_AND_EVOLUTION
    public static void AssignSpiritDuty(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int slotIdx,
        SpiritDutyKind targetDuty)
    {
        if (slotIdx < 0 || slotIdx >= profile.Pool.Count)
            return;

        if (slotIdx == profile.ActiveSlotIndex)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgDutyCannotWhileActive);
            return;
        }

        var sp = profile.Pool[slotIdx];
        if (sp.PendingDutyBags > 0 && sp.Duty is not SpiritDutyKind.None and not SpiritDutyKind.CastleWork)
            DeliverPendingExpeditionLoot(em, world, in player, sp, sp.Duty);

        sp.Duty = targetDuty;
        sp.DutyStartedUnixMs = targetDuty == SpiritDutyKind.None ? 0 : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        Vault.Instance?.MarkDirty();
        if (Vault.Instance != null)
            Nexus.SyncFollowerCrossState(Vault.Instance, true);

        SyncProfileHud(em, profile, player.CharacterEntity);

        string label = Duties.GetDutyLabel(targetDuty);
        string msg = targetDuty == SpiritDutyKind.CastleWork
            ? string.Format(Phrases.Turkish, Phrases.MsgDutyCastleAssigned, sp.DisplayName, Duties.ComputeSpiritCastleSpeedPct(sp))
            : targetDuty == SpiritDutyKind.None
                ? string.Format(Phrases.Turkish, Phrases.MsgDutyCleared, sp.DisplayName)
                : string.Format(Phrases.Turkish, Phrases.MsgDutyExpeditionAssigned, sp.DisplayName, label);
        Bridge.SendChat(em, player.UserComponent, msg);
    }

    public static void EvolveSpiritWithShards(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, int slotIdx)
    {
        if (slotIdx < 0 || slotIdx >= profile.Pool.Count)
            return;

        if (profile.AncientShards < Duties.ShardsRequiredForEvolution)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgEvolveNotEnoughShards, profile.AncientShards, Duties.ShardsRequiredForEvolution));
            return;
        }

        var sp = profile.Pool[slotIdx];
        profile.AncientShards -= Duties.ShardsRequiredForEvolution;

        if (!sp.IsShiny)
        {
            sp.IsShiny = true;
            sp.AttackBonus = Math.Round(sp.AttackBonus * 1.20 + 0.4, 2);
            sp.CritBonus = Math.Round(sp.CritBonus * 1.20 + 0.4, 2);
            sp.SpeedBonus = Math.Round(sp.SpeedBonus * 1.20 + 0.3, 2);
            sp.LeechBonus = Math.Round(sp.LeechBonus * 1.20 + 0.2, 2);
            sp.HealthBonus = Math.Round(sp.HealthBonus * 1.20 + 0.8, 2);

            if (Summoner.TryGetActiveSession(player.PlatformId, out var sess) && sess.SpiritId == sp.Id && Bridge.Exists(em, sess.SpiritEntity))
                Summoner.ApplySpiritStatsToEntity(em, profile, sp, sess, 1.0f);

            Vault.Instance?.MarkDirty();
            if (Vault.Instance != null)
                Nexus.SyncFollowerCrossState(Vault.Instance, true);
            SyncProfileHud(em, profile, player.CharacterEntity);
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgEvolvedToShiny, sp.DisplayName));
            return;
        }

        sp.AttackBonus = Math.Round(sp.AttackBonus + 0.4, 2);
        sp.CritBonus = Math.Round(sp.CritBonus + 0.4, 2);
        sp.SpeedBonus = Math.Round(sp.SpeedBonus + 0.3, 2);
        sp.LeechBonus = Math.Round(sp.LeechBonus + 0.2, 2);
        sp.HealthBonus = Math.Round(sp.HealthBonus + 0.8, 2);

        Summoner.TryGetActiveSession(player.PlatformId, out var activeSess);
        double bonusXp = 450.0 + sp.Level * 15.0;
        Captures.GrantSpiritXpAndLevelUp(em, in player, profile, sp, activeSess, bonusXp);
        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgShinyEmpowered, sp.DisplayName, bonusXp));
    }

    // LOOT_DELIVERY
    private static void DeliverPendingExpeditionLoot(
        EntityManager em,
        World world,
        in PlayerActor player,
        SpiritRecord sp,
        SpiritDutyKind duty)
    {
        int bags = Math.Clamp(sp.PendingDutyBags, 1, 12);
        sp.PendingDutyBags = 0;

        double mult = (1.0 + Math.Min(1.5, sp.Level * 0.025) + sp.PrestigeStars * 0.20) * (sp.IsShiny ? 1.25 : 1.0) * bags;
        (string Primary, int BaseP, string Secondary, int BaseS) = PickRewardTable(duty, sp.Level);

        int qtyP = Math.Max(4, (int)Math.Round(BaseP * mult));
        int qtyS = Math.Max(1, (int)Math.Round(BaseS * mult));

        if (Auras.TryFindItemGuidByName(world, Primary, out var guidP))
            Auras.TryAddItemToPlayer(em, world, player.CharacterEntity, guidP, qtyP);
        if (Auras.TryFindItemGuidByName(world, Secondary, out var guidS))
            Auras.TryAddItemToPlayer(em, world, player.CharacterEntity, guidS, qtyS);

        Bridge.SendChat(
            em,
            player.UserComponent,
            string.Format(Phrases.Turkish, Phrases.MsgExpeditionLootDelivered, sp.DisplayName, Duties.GetDutyLabel(duty), qtyP, qtyS));
    }

    private static (string Primary, int BaseP, string Secondary, int BaseS) PickRewardTable(SpiritDutyKind duty, int level)
    {
        lock (Rng)
        {
            return duty switch
            {
                SpiritDutyKind.WoodExpedition => (
                    "Item_Ingredient_Wood",
                    Rng.Next(36, 56),
                    level >= 35 ? "Item_Ingredient_ReinforcedPlank" : "Item_Ingredient_Plank",
                    level >= 35 ? Rng.Next(2, 4) : Rng.Next(5, 9)),

                SpiritDutyKind.MineralExpedition => (
                    level >= 40 ? "Item_Ingredient_IronOre" : "Item_Ingredient_CopperOre",
                    Rng.Next(22, 36),
                    level >= 45 ? "Item_Ingredient_Quartz" : "Item_Ingredient_StoneBrick",
                    Rng.Next(4, 8)),

                SpiritDutyKind.HerbExpedition => (
                    level >= 35 ? "Item_Ingredient_Plant_Cotton" : "Item_Ingredient_Plant_BloodRose",
                    Rng.Next(18, 30),
                    level >= 45 ? "Item_Ingredient_Plant_GhostShroom" : "Item_Ingredient_Plant_MourningLily",
                    Rng.Next(8, 15)),

                _ => (
                    "Item_Ingredient_BloodEssence_T01",
                    Rng.Next(32, 54),
                    level >= 40 ? "Item_Ingredient_BloodEssence_T02" : "Item_Ingredient_Coin_Copper",
                    level >= 40 ? Rng.Next(1, 3) : Rng.Next(10, 18))
            };
        }
    }

    private static void GrantSilentOrOnlineXp(
        EntityManager em,
        World world,
        PlayerSoulProfile profile,
        SpiritRecord sp,
        double xp,
        ref PlayerActor cachedPlayer,
        ref bool resolvedOnline)
    {
        if (!resolvedOnline)
        {
            TryResolveConnectedPlayer(em, world, profile.PlatformId, out cachedPlayer);
            resolvedOnline = true;
        }

        if (cachedPlayer.CharacterEntity != Entity.Null && cachedPlayer.UserComponent.IsConnected)
        {
            Summoner.TryGetActiveSession(profile.PlatformId, out var sess);
            Captures.GrantSpiritXpAndLevelUp(em, in cachedPlayer, profile, sp, sess, xp);
        }
        else
        {
            Formulas.AdvanceSpiritLevelsOffline(sp, xp);
        }
    }

    public static bool TryResolveConnectedPlayer(EntityManager em, World world, ulong platformId, out PlayerActor actor)
    {
        actor = default;
        if (!_queryReady || _queryWorld != world)
        {
            _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
            _queryWorld = world;
            _queryReady = true;
        }

        if (_playerQuery.IsEmptyIgnoreFilter)
            return false;

        var arr = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < arr.Length; i++)
            {
                if (Bridge.TryResolvePlayer(em, arr[i], out var p) && p.PlatformId == platformId && p.UserComponent.IsConnected)
                {
                    actor = p;
                    return true;
                }
            }
        }
        finally
        {
            if (arr.IsCreated)
                arr.Dispose();
        }

        return false;
    }

    public static void SyncProfileHud(EntityManager em, PlayerSoulProfile profile, Entity explicitChar)
    {
        float curHp = 0f, maxHp = 0f;
        bool bat = false;
        string focus = string.Empty;

        if (Summoner.TryGetActiveSession(profile.PlatformId, out var sess))
        {
            bat = sess.IsBatPhased;
            focus = sess.FocusTargetName;
            if (Bridge.Exists(em, sess.SpiritEntity) && Bridge.TryRead<Health>(em, sess.SpiritEntity, out var hp))
            {
                curHp = hp.Value;
                maxHp = hp.MaxHealth._Value;
            }
        }

        Vault.Instance?.WriteHudSnapshot(profile, curHp, maxHp, bat, focus, explicitChar);
    }
}
