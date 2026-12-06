using System;
using System.Collections.Concurrent;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

public static partial class Captures
{
    // ENEMY_KILL_XP_AND_SOUL_CAPTURE
    private static void HandleEnemyUnitKilledByPlayerOrSpirit(
        EntityManager em,
        World world,
        in PlayerActor player,
        Entity victim,
        Entity responsibleSpirit)
    {
        if (Bridge.Has<PlayerCharacter>(em, victim) || Summoner.TryGetSessionBySpiritEntity(victim, out _))
            return;

        if (Bridge.TryRead<Follower>(em, victim, out var vFol) &&
            vFol.Followed._Value != Entity.Null &&
            Bridge.Has<PlayerCharacter>(em, vFol.Followed._Value))
        {
            return;
        }

        if (Bridge.Has<Minion>(em, victim) || Bridge.Has<IsMinion>(em, victim))
        {
            if (Bridge.TryTraceRootActor(em, victim, victim, out _, out _))
                return;

            if (Bridge.TryRead<LifeTime>(em, victim, out var mLt) &&
                mLt.Duration is > 0f and <= 60f &&
                mLt.EndAction != LifeTimeEndAction.None)
            {
                return;
            }
        }

        var guid = Bridge.ReadPrefabGuid(em, victim);
        if (guid._Value == 0)
            return;

        string prefabName = Bridge.ResolvePrefabName(guid, world);
        bool hasUnitCat = Bridge.TryRead<EntityCategory>(em, victim, out var cat);
        if (hasUnitCat)
        {
            if (cat.MainCategory != MainEntityCategory.Unit)
                return;

            if (cat.UnitCategory is UnitCategory.CastleObject or UnitCategory.TargetDummy or UnitCategory.PlayerVampire or UnitCategory.Fish)
                return;
        }
        else if (string.IsNullOrWhiteSpace(prefabName) || !prefabName.StartsWith("CHAR_", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!string.IsNullOrEmpty(prefabName) && (
            prefabName.Contains("Breakable", StringComparison.OrdinalIgnoreCase) ||
            prefabName.Contains("TargetDummy", StringComparison.OrdinalIgnoreCase) ||
            prefabName.Contains("BatVampire", StringComparison.OrdinalIgnoreCase) ||
            prefabName.EndsWith("_Clone", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        int rawMobLevel = Bridge.TryRead<UnitLevel>(em, victim, out var ul) ? ul.Level._Value : 1;
        int mobLevel = Math.Max(1, rawMobLevel);
        float maxHp = Bridge.TryRead<Health>(em, victim, out var vHp) ? vHp.MaxHealth._Value : 0f;
        bool isVBlood = Bridge.Has<VBloodUnit>(em, victim) || Bridge.Has<VBloodConsumeSource>(em, victim);

        if (maxHp <= 0.1f)
            return;

        var vault = Vault.Instance;
        if (vault == null)
            return;

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        int maxPool = Math.Max(1, Knobs.Instance.MaxPoolSize.Value);
        var syn = Blessings.EvaluateSynergies(profile.Pool, maxPool);

        if (Summoner.TryGetActiveSession(player.PlatformId, out var activeSession) &&
            !activeSession.IsBatPhased &&
            Bridge.Exists(em, activeSession.SpiritEntity) &&
            activeSession.SlotIndex >= 0 &&
            activeSession.SlotIndex < profile.Pool.Count)
        {
            var activeSpirit = profile.Pool[activeSession.SlotIndex];
            bool killedBySpirit = responsibleSpirit != Entity.Null && responsibleSpirit == activeSession.SpiritEntity;
            double rawXp;
            lock (Rng)
            {
                rawXp = Formulas.RollVictimRawXp(mobLevel, isVBlood, Rng);
            }

            double synMult = syn.HasAncientHarmony ? 1.20 : 1.0;
            double finalXp = Formulas.ApplyKillAttributionFactor(rawXp, killedBySpirit, synMult);

            GrantSpiritXpAndLevelUp(em, in player, profile, activeSpirit, activeSession, finalXp);
            Auras.ProcessKillLootBlessing(em, world, in player, activeSpirit);
        }

        if (profile.Pool.Count >= maxPool)
            return;

        if (!Filters.PassesPreRollFilter(profile, mobLevel, isVBlood, guid._Value))
            return;

        string displayName = Nomenclature.ResolveUnitDisplayName(em, victim, prefabName, isVBlood);
        double captureChance = Math.Round(Formulas.CalculateCapturePercent(mobLevel, isVBlood), 1);

        double rawRoll;
        bool isShiny;
        lock (Rng)
        {
            rawRoll = Rng.NextDouble() * 100.0;
            isShiny = Rng.NextDouble() * 100.0 < Knobs.Instance.ShinyChancePercent.Value;
        }

        bool rollSucceeded = captureChance > 0.0 && rawRoll < captureChance;
        if (!rollSucceeded || !Filters.PassesPostRollFilter(profile, isShiny))
            return;

        float curActiveHp = 0f, maxActiveHp = 0f;
        bool batPhased = false;
        string focusName = string.Empty;

        var archetype = Bridge.ClassifyArchetype(em, victim, prefabName, isVBlood);

        System.Collections.Generic.List<int> rolledBlessings;
        lock (Rng)
        {
            rolledBlessings = Blessings.RollBlessingsForSpirit(archetype, isShiny, Rng);
        }

        double initMult = isShiny ? 1.20 : 1.0;
        var captured = new SpiritRecord
        {
            PrefabGuid = guid._Value,
            PrefabName = prefabName,
            OriginalName = displayName,
            Archetype = archetype,
            IsVBlood = isVBlood,
            IsShiny = isShiny,
            CapturedMobLevel = mobLevel,
            Level = 1,
            AttackBonus = Math.Round(1.0 * initMult, 2),
            CritBonus = Math.Round(1.0 * initMult, 2),
            SpeedBonus = Math.Round(1.0 * initMult, 2),
            LeechBonus = Math.Round(0.6 * initMult, 2),
            HealthBonus = Math.Round(2.0 * initMult, 2),
            BlessingIds = rolledBlessings
        };

        profile.Pool.Add(captured);
        int slotNumber = profile.Pool.Count;
        if (slotNumber == 1 || profile.SelectedSlotIndex < 0 || profile.SelectedSlotIndex >= slotNumber)
            profile.SelectedSlotIndex = 0;

        if (Summoner.TryGetActiveSession(player.PlatformId, out var curSess))
        {
            batPhased = curSess.IsBatPhased;
            focusName = curSess.FocusTargetName;
            if (Bridge.Exists(em, curSess.SpiritEntity))
            {
                Summoner.ApplySpiritStatsToEntity(em, profile, profile.Pool[curSess.SlotIndex], curSess);
                if (Bridge.TryRead<Health>(em, curSess.SpiritEntity, out var sHp))
                {
                    curActiveHp = sHp.Value;
                    maxActiveHp = sHp.MaxHealth._Value;
                }
            }
        }

        vault.MarkDirty();
        vault.WriteHudSnapshot(profile, curActiveHp, maxActiveHp, batPhased, focusName, player.CharacterEntity);
        vault.FlushIfDirtyThrottled(true);

        string blessingTitles = Blessings.JoinBlessingTitles(rolledBlessings);
        if (isShiny)
        {
            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(Phrases.Turkish, Phrases.MsgCapturedShiny, captured.DisplayName, slotNumber, blessingTitles));
        }
        else
        {
            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(Phrases.Turkish, Phrases.MsgCapturedNormal, captured.DisplayName, slotNumber, mobLevel, blessingTitles));
        }
    }

    // XP_GRANT_HELPER
    public static void GrantSpiritXpAndLevelUp(
        EntityManager em,
        in PlayerActor player,
        PlayerSoulProfile profile,
        SpiritRecord spirit,
        ActiveSpiritSession? activeSession,
        double amount)
    {
        int maxLv = Formulas.GetMaxSpiritLevel();
        if (spirit.Level >= maxLv)
        {
            spirit.Level = maxLv;
            spirit.CurrentXp = 0.0;
            return;
        }

        if (amount <= 0.01)
            return;

        spirit.CurrentXp = Math.Round(spirit.CurrentXp + amount, 2);
        spirit.TotalEarnedXp = Math.Round(spirit.TotalEarnedXp + amount, 2);

        bool leveledUp = false;
        int safety = 0;
        while (spirit.Level < maxLv && safety++ < 120)
        {
            double req = Formulas.CalculateRequiredXp(spirit.Level);
            if (spirit.CurrentXp < req)
                break;

            spirit.CurrentXp = Math.Round(spirit.CurrentXp - req, 2);
            spirit.Level++;
            leveledUp = true;

            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(
                    Phrases.Turkish,
                    Phrases.MsgSpiritLevelUp,
                    spirit.DisplayName,
                    spirit.Level));
        }

        if (spirit.Level >= maxLv)
        {
            spirit.Level = maxLv;
            spirit.CurrentXp = 0.0;
        }

        float curHp = 0f, maxHp = 0f;
        bool batPhased = false;
        string focusName = string.Empty;

        if (activeSession != null)
        {
            batPhased = activeSession.IsBatPhased;
            focusName = activeSession.FocusTargetName;
            if (Bridge.Exists(em, activeSession.SpiritEntity))
            {
                if (leveledUp && profile.ActiveSlotIndex >= 0 && profile.ActiveSlotIndex < profile.Pool.Count)
                    Summoner.ApplySpiritStatsToEntity(em, profile, profile.Pool[profile.ActiveSlotIndex], activeSession);

                if (Bridge.TryRead<Health>(em, activeSession.SpiritEntity, out var hp))
                {
                    curHp = hp.Value;
                    maxHp = hp.MaxHealth._Value;
                }
            }
        }

        Vault.Instance?.MarkDirty();
        Vault.Instance?.WriteHudSnapshot(profile, curHp, maxHp, batPhased, focusName, player.CharacterEntity);
    }

    private static void CleanupOldEntries(double now)
    {
        if (now - _lastCleanupTime < 30.0)
            return;

        _lastCleanupTime = now;
        foreach (var kv in ProcessedDeaths)
        {
            if (now - kv.Value > 60.0)
                ProcessedDeaths.TryRemove(kv.Key, out _);
        }
    }

    public static void Reset()
    {
        ProcessedDeaths.Clear();
        _lastCleanupTime = 0.0;
    }
}
