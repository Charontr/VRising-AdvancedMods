using System;
using System.Collections.Generic;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Network;
using ProjectM.Shared;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

public static partial class Orders
{
    // POOL_OPERATIONS
    private static void ToggleLockAtSlot(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, int idx, bool silent)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[idx];
        spirit.IsLocked = !spirit.IsLocked;
        Vault.Instance?.MarkDirty();
        SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);

        if (!silent)
        {
            string stateTxt = spirit.IsLocked ? Phrases.BtnLock : Phrases.BtnUnlock;
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgLockToggled, spirit.DisplayName, stateTxt));
        }
    }

    private static void RenameSpiritAtSlot(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, int idx, string rawName)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[idx];
        string clean = Phrases.SanitizeAsciiAndTurkish(rawName);
        if (clean.Length > 22)
            clean = clean[..22].Trim();

        spirit.CustomName = clean;
        Vault.Instance?.MarkDirty();
        SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgRenamed, idx + 1, spirit.DisplayName));
    }

    private static void DeleteSpiritAtSlot(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int idx)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var target = profile.Pool[idx];
        if (Cargo.BlocksRemoval(target))
        {
            Bridge.SendChat(em, player.UserComponent, Locale.Get("Önce ruhun görevini bitir ve görev çantasını boşalt."));
            return;
        }

        if (target.IsLocked)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgLockedCannotDelete, target.DisplayName));
            return;
        }

        Armory.UnequipAllSpiritItems(em, world, in player, profile, idx, true, false);
        Summoner.ForcePurgeSpiritFromWorld(em, world, in player, target);

        string removedName = target.DisplayName;
        profile.Pool.RemoveAt(idx);
        Summoner.ReindexAfterPoolRemoval(player.PlatformId, profile);
        Vault.NormalizeSlots(profile);

        Vault.Instance?.MarkDirty();
        SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgDeleted, removedName));
    }

    private static void FuseSpirits(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int dstIdx,
        int sacIdx)
    {
        if (dstIdx < 0 || dstIdx >= profile.Pool.Count || sacIdx < 0 || sacIdx >= profile.Pool.Count)
            return;

        if (dstIdx == sacIdx)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgFuseSameSlot);
            return;
        }

        var dstSpirit = profile.Pool[dstIdx];
        var sacSpirit = profile.Pool[sacIdx];
        int maxLv = Formulas.GetMaxSpiritLevel();
        if (dstSpirit.Level >= maxLv)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgSpiritAlreadyMaxLevel, dstSpirit.DisplayName, maxLv));
            return;
        }

        if (Cargo.BlocksRemoval(sacSpirit))
        {
            Bridge.SendChat(em, player.UserComponent, Locale.Get("Önce ruhun görevini bitir ve görev çantasını boşalt."));
            return;
        }

        if (sacSpirit.IsLocked)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgLockedCannotDelete, sacSpirit.DisplayName));
            return;
        }

        Armory.UnequipAllSpiritItems(em, world, in player, profile, sacIdx, true, false);
        Summoner.ForcePurgeSpiritFromWorld(em, world, in player, sacSpirit);

        double transferXp = Formulas.CalculateFusionTransferXp(sacSpirit.TotalEarnedXp, sacSpirit.Level);
        string sacName = sacSpirit.DisplayName;

        profile.Pool.RemoveAt(sacIdx);
        Summoner.ReindexAfterPoolRemoval(player.PlatformId, profile);

        int newDstIdx = profile.Pool.FindIndex(s => s.Id == dstSpirit.Id);
        if (newDstIdx >= 0)
            profile.SelectedSlotIndex = newDstIdx;

        Vault.NormalizeSlots(profile);

        Summoner.TryGetActiveSession(player.PlatformId, out var currentActive);
        Bridge.SendChat(
            em,
            player.UserComponent,
            string.Format(Phrases.Turkish, Phrases.MsgFused, sacName, dstSpirit.DisplayName, transferXp.ToString("0.#", Phrases.Turkish)));

        Captures.GrantSpiritXpAndLevelUp(em, in player, profile, dstSpirit, currentActive, transferXp);
    }

    private static void PrestigeSpiritAtSlot(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, int idx)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[idx];
        int reqLv = Formulas.GetPrestigeMinLevel();

        if (spirit.PrestigeStars >= Formulas.MaxPrestigeStars)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgPrestigeMaxed, spirit.DisplayName, Formulas.MaxPrestigeStars));
            return;
        }

        if (spirit.Level < reqLv)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgPrestigeLowLevel, spirit.DisplayName, reqLv, spirit.Level));
            return;
        }

        spirit.PrestigeStars++;
        spirit.Level = 1;
        spirit.CurrentXp = 0.0;
        spirit.RollHistory.Clear();

        double baseInit = (spirit.IsShiny ? 1.20 : 1.0) * (1.0 + spirit.PrestigeStars * 0.10);
        spirit.AttackBonus = Math.Round(1.0 * baseInit, 2);
        spirit.CritBonus = Math.Round(1.0 * baseInit, 2);
        spirit.SpeedBonus = Math.Round(1.0 * baseInit, 2);
        spirit.LeechBonus = Math.Round(0.6 * baseInit, 2);
        spirit.HealthBonus = Math.Round(2.0 * baseInit, 2);

        if (Summoner.TryGetActiveSession(player.PlatformId, out var sess) && sess.SpiritId == spirit.Id && Bridge.Exists(em, sess.SpiritEntity))
            Summoner.ApplySpiritStatsToEntity(em, profile, spirit, sess, 1.0f);

        Vault.Instance?.MarkDirty();
        SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgPrestiged, spirit.DisplayName, spirit.PrestigeStars));
    }

    private static void SendSpiritGearSummaryChat(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int idx)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[idx];
        var (sum, items) = Catalog.ComputeSpiritGear(em, world, spirit);
        if (items.Count == 0)
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgNoEquippedItems, spirit.DisplayName));
            return;
        }

        Bridge.SendChat(
            em,
            player.UserComponent,
            $"{spirit.DisplayName} - {string.Format(Phrases.Turkish, Phrases.InvTooltipGearLine, sum.TotalGearLevel.ToString("0.#", Phrases.Turkish), sum.EquippedCount, sum.DefensePercent.ToString("0.#", Phrases.Turkish), sum.AttackPercent.ToString("0.#", Phrases.Turkish))}");

        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            Bridge.SendChat(em, player.UserComponent, $" - [{SpiritRecord.GetEquipSlotLabel(it.Slot)}] {it.DisplayName}: {it.StatSummary}");
        }
    }

    private static void SendPoolChatList(EntityManager em, in PlayerActor player, PlayerSoulProfile profile)
    {
        if (profile.Pool.Count == 0)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgPoolEmpty);
            return;
        }

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        int maxLv = Formulas.GetMaxSpiritLevel();
        for (int i = 0; i < profile.Pool.Count; i++)
        {
            var s = profile.Pool[i];
            int cd = s.GetRemainingCooldownSeconds(nowMs);
            string tag = i == profile.ActiveSlotIndex ? global::AdvancedFollowers.Locale.Get(" [AKTİF]") : (cd > 0 ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get(" [{0} sn]"), (object)(cd)) : string.Empty);
            string shiny = s.IsShiny ? global::AdvancedFollowers.Locale.Get("[Kadim] ") : string.Empty;
            string xpPart = s.Level >= maxLv ? global::AdvancedFollowers.Locale.Get("AZAMİ") : $"{Math.Round(s.CurrentXp)}/{Formulas.CalculateRequiredXp(s.Level)} XP";
            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("#{0} {1}{2} (Sv.{3} | {4} | Ekipman: {5}/8){6}"), (object)(i + 1), (object)(shiny), (object)(s.DisplayName), (object)(s.Level), (object)(xpPart), (object)(s.Equipment.Count), (object)(tag)));
        }
    }

    private static void CycleSpiritDutyAtSlot(EntityManager em, World world, in PlayerActor player, PlayerSoulProfile profile, int idx)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        var next = Duties.NextDuty(profile.Pool[idx].Duty);
        Expeditions.AssignSpiritDuty(em, world, in player, profile, idx, next);
    }

    private static void HandleDutyChatCommand(EntityManager em, World world, in PlayerActor player, PlayerSoulProfile profile, int idx, string modeWord)
    {
        if (idx < 0 || idx >= profile.Pool.Count)
            return;

        string norm = Phrases.NormalizeForMatch(modeWord);
        SpiritDutyKind target = norm switch
        {
            "castle" or "station" or "kale" or "istasyon" => SpiritDutyKind.CastleWork,
            "wood" or "forest" or "odun" or "orman" => SpiritDutyKind.WoodExpedition,
            "mining" or "ore" or "maden" or "cevher" => SpiritDutyKind.MineralExpedition,
            "herb" or "plant" or "bitki" or "ot" => SpiritDutyKind.HerbExpedition,
            "essence" or "blood" or "esans" or "kan" => SpiritDutyKind.EssenceExpedition,
            "cancel" or "stop" or "idle" or "iptal" or "dur" or "bos" => SpiritDutyKind.None,
            _ => Duties.NextDuty(profile.Pool[idx].Duty)
        };

        Expeditions.AssignSpiritDuty(em, world, in player, profile, idx, target);
    }

    private static void SyncHudImmediate(EntityManager em, ulong platformId, PlayerSoulProfile profile, Entity explicitPlayerChar = default)
    {
        float curHp = 0f, maxHp = 0f;
        bool bat = false;
        string focus = string.Empty;

        if (Summoner.TryGetActiveSession(platformId, out var sess))
        {
            bat = sess.IsBatPhased;
            focus = sess.FocusTargetName;
            if (Bridge.Exists(em, sess.SpiritEntity) && Bridge.TryRead<Health>(em, sess.SpiritEntity, out var hp))
            {
                curHp = hp.Value;
                maxHp = hp.MaxHealth._Value;
            }
        }

        Vault.Instance?.WriteHudSnapshot(profile, curHp, maxHp, bat, focus, explicitPlayerChar);
    }
}

