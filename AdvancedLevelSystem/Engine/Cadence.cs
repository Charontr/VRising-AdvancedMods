using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Hooks;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Haste
{
    // CORE_HASTE_APPLICATION
    private static void ApplyCharacterHaste(
        EntityManager em,
        World world,
        Entity charEntity,
        float speedPct,
        double gameNow,
        ref BarState state,
        Dictionary<int, double> cooldownMap)
    {
        if (Runtime.TryRead<Shapeshift>(em, charEntity, out var shift) && shift.IsShapeshifted)
            speedPct = 0f;

        if (Runtime.TryRead<AbilityBar_Shared>(em, charEntity, out var bar))
        {
            bool changed = SyncBarRates(ref bar, speedPct, ref state, true);
            if (speedPct > 0.05f && bar.CastStartedCounter != 0 && bar.CastStartedCounter != state.LastScaledCastCounter)
            {
                if (TryScaleActiveCastTimers(em, world, ref bar, speedPct))
                    changed = true;
                state.LastScaledCastCounter = bar.CastStartedCounter;
            }

            if (changed)
                Runtime.TryWrite(em, charEntity, in bar);
        }

        if (speedPct > 0.05f && gameNow > 0.001)
            SyncWeaponSlotCooldowns(em, world, charEntity, speedPct, gameNow, cooldownMap);
    }

    private static bool SyncBarRates(ref AbilityBar_Shared bar, float speedPct, ref BarState state, bool recordState)
    {
        float nextPrimary = ComputeBoostedStat(bar.PrimaryAttackSpeed._Value, state.LastSetPrimary, state.LastBonusPrimary, speedPct, out float bonusPrimary);
        float nextAbility = ComputeBoostedStat(bar.AbilityAttackSpeed._Value, state.LastSetAbility, state.LastBonusAbility, speedPct, out float bonusAbility);
        float nextPrimaryCd = ComputeBoostedStat(bar.PrimaryCooldownRecoveryRate._Value, state.LastSetPrimaryCd, state.LastBonusPrimaryCd, speedPct, out float bonusPrimaryCd);
        float nextWeaponCd = ComputeBoostedStat(bar.WeaponCooldownRecoveryRate._Value, state.LastSetWeaponCd, state.LastBonusWeaponCd, speedPct, out float bonusWeaponCd);

        bool changed =
            MathF.Abs(nextPrimary - bar.PrimaryAttackSpeed._Value) > 0.0005f ||
            MathF.Abs(nextAbility - bar.AbilityAttackSpeed._Value) > 0.0005f ||
            MathF.Abs(nextPrimaryCd - bar.PrimaryCooldownRecoveryRate._Value) > 0.0005f ||
            MathF.Abs(nextWeaponCd - bar.WeaponCooldownRecoveryRate._Value) > 0.0005f;

        if (changed)
        {
            bar.PrimaryAttackSpeed._Value = nextPrimary;
            bar.AbilityAttackSpeed._Value = nextAbility;
            bar.PrimaryCooldownRecoveryRate._Value = nextPrimaryCd;
            bar.WeaponCooldownRecoveryRate._Value = nextWeaponCd;
        }

        if (recordState)
        {
            state.LastSetPrimary = nextPrimary;
            state.LastBonusPrimary = bonusPrimary;
            state.LastSetAbility = nextAbility;
            state.LastBonusAbility = bonusAbility;
            state.LastSetPrimaryCd = nextPrimaryCd;
            state.LastBonusPrimaryCd = bonusPrimaryCd;
            state.LastSetWeaponCd = nextWeaponCd;
            state.LastBonusWeaponCd = bonusWeaponCd;
        }

        return changed;
    }

    private static float ComputeBoostedStat(float cur, float lastSet, float lastBonus, float speedPct, out float bonus)
    {
        float clean = lastBonus > 0f && MathF.Abs(cur - lastSet) <= 0.001f ? cur - lastBonus : cur;
        if (clean <= 0.05f)
            clean = 1.0f;

        bonus = speedPct > 0.01f ? clean * (speedPct * 0.01f) : 0f;
        return MathF.Max(0.1f, clean + bonus);
    }

    private static bool TryScaleActiveCastTimers(EntityManager em, World world, ref AbilityBar_Shared bar, float speedPct)
    {
        Entity castAb = bar.CastAbility._Entity;
        Entity castGrp = bar.CastGroup._Entity;
        if (!IsWeaponOrPrimaryCast(em, world, castAb, castGrp, bar.CastAbilityPrefabGuid, bar.CastGroupPrefabGuid))
            return false;

        float mult = 1f + speedPct * 0.01f;
        bool modified = false;

        if (Runtime.Exists(em, castAb) && Runtime.TryRead<AbilityCastTimeData>(em, castAb, out var castData))
        {
            float baseCast = castData.MaxCastTime._Value;
            if (bar.CastTime > 0.025f && baseCast > 0.025f && bar.CastTime >= baseCast * 0.985f)
            {
                bar.CastTime = MathF.Max(0.025f, bar.CastTime / mult);
                modified = true;
            }

            float basePost = castData.PostCastTime._Value;
            if (bar.PostCastTime > 0.02f && basePost > 0.02f && bar.PostCastTime >= basePost * 0.985f)
            {
                bar.PostCastTime = MathF.Max(0.02f, bar.PostCastTime / mult);
                modified = true;
            }
        }

        if (bar.IsChargeUp && Runtime.Exists(em, castAb) && Runtime.TryRead<AbilityChargeUpData>(em, castAb, out var chgData))
        {
            var chg = bar.ChargeUpData;
            bool chgChanged = false;
            if (chgData.MinChargeTime._Value > 0.02f && chg.MinChargeTime >= chgData.MinChargeTime._Value * 0.985f)
            {
                chg.MinChargeTime = MathF.Max(0.025f, chg.MinChargeTime / mult);
                chgChanged = true;
            }

            if (chgData.MaxChargeTime._Value > 0.02f && chg.MaxChargeTime >= chgData.MaxChargeTime._Value * 0.985f)
            {
                chg.MaxChargeTime = MathF.Max(0.035f, chg.MaxChargeTime / mult);
                chgChanged = true;
            }

            if (chgChanged)
            {
                bar.ChargeUpData = chg;
                modified = true;
            }
        }

        if (bar.GlobalCooldown > 0.05f)
        {
            bar.GlobalCooldown = MathF.Max(0.04f, bar.GlobalCooldown / mult);
            modified = true;
        }

        return modified;
    }

    // SLOT_AND_RELOAD_COOLDOWNS
    private static void SyncWeaponSlotCooldowns(
        EntityManager em,
        World world,
        Entity charEntity,
        float speedPct,
        double gameNow,
        Dictionary<int, double> cooldownMap)
    {
        if (!Runtime.Has<AbilityGroupSlotBuffer>(em, charEntity))
            return;

        try
        {
            var slots = em.GetBuffer<AbilityGroupSlotBuffer>(charEntity);
            for (int s = 0; s < slots.Length; s++)
            {
                Entity slotEnt = slots[s].GroupSlotEntity._Entity;
                if (!Runtime.Exists(em, slotEnt) || !Runtime.TryRead<AbilityGroupSlot>(em, slotEnt, out var grpSlot))
                    continue;

                Entity grpEnt = grpSlot.StateEntity._Entity;
                if (!Runtime.Exists(em, grpEnt))
                    continue;

                bool isWeaponSlot = grpSlot.SlotId == 0 || Runtime.Has<WeaponAbilityData>(em, grpEnt);
                if (!isWeaponSlot && grpSlot.SlotId <= 2 && Runtime.TryRead<PrefabGUID>(em, grpEnt, out var gGuid))
                    isWeaponSlot = Branches.IsWeaponAbilityToken(string.Empty, Resolver.ResolvePrefabName(gGuid, world));

                if (isWeaponSlot)
                    TryScaleGroupCooldown(em, grpEnt, speedPct, gameNow, cooldownMap);
            }
        }
        catch
        {
        }
    }

    private static void TryScaleGroupCooldown(
        EntityManager em,
        Entity grpEnt,
        float speedPct,
        double gameNow,
        Dictionary<int, double> cooldownMap)
    {
        if (!Runtime.TryRead<AbilityCooldownState>(em, grpEnt, out var cdState))
            return;

        float rem = (float)(cdState.CooldownEndTime - gameNow);
        if (rem <= 0.06f || rem > 180f)
            return;

        int key = grpEnt.Index;
        if (cooldownMap.TryGetValue(key, out double lastEnd) && Math.Abs(cdState.CooldownEndTime - lastEnd) <= 0.025)
            return;

        bool needsScale = true;
        if (Runtime.TryRead<AbilityCooldownData>(em, grpEnt, out var cdData) && !cdData.IgnoreCooldownModifier)
        {
            float baseCd = cdData.Cooldown._Value;
            if (baseCd > 0.05f && cdState.CurrentCooldown < baseCd / (1f + speedPct * 0.005f))
                needsScale = false;
        }

        if (needsScale)
        {
            float mult = 1f + speedPct * 0.01f;
            float nextRem = MathF.Max(0.05f, rem / mult);
            cdState.CooldownEndTime = gameNow + nextRem;
            if (cdState.CurrentCooldown > 0.05f)
                cdState.CurrentCooldown = MathF.Max(0.05f, cdState.CurrentCooldown / mult);
            Runtime.TryWrite(em, grpEnt, in cdState);
        }

        cooldownMap[key] = cdState.CooldownEndTime;
    }

    // WEAPON_RESOLUTION_HELPERS
    private static bool IsWeaponOrPrimaryCast(
        EntityManager em,
        World world,
        Entity castAb,
        Entity castGrp,
        PrefabGUID abGuid,
        PrefabGUID grpGuid)
    {
        if (Runtime.Exists(em, castAb) &&
            Runtime.TryRead<AbilityState>(em, castAb, out var abState) &&
            (abState.AbilityTypeFlag & AbilityTypeFlag.Primary) != 0)
        {
            return true;
        }

        if (Runtime.Exists(em, castGrp) && Runtime.Has<WeaponAbilityData>(em, castGrp))
            return true;

        string abName = abGuid._Value != 0 ? Resolver.ResolvePrefabName(abGuid, world) : string.Empty;
        string grpName = grpGuid._Value != 0 ? Resolver.ResolvePrefabName(grpGuid, world) : string.Empty;
        return Branches.IsWeaponAbilityToken(abName, grpName);
    }

    private static float ResolveServerSpeedPct(
        EntityManager em,
        World world,
        Entity charEnt,
        in PlayerCharacter pc,
        in User user,
        double clock,
        ref BarState state)
    {
        int wGuidHash = 0;
        Entity slotEnt = Entity.Null;
        if (Runtime.TryRead<Equipment>(em, charEnt, out var eq))
        {
            wGuidHash = eq.WeaponSlot.SlotId._Value;
            slotEnt = eq.WeaponSlot.SlotEntity._Entity;
        }

        if (wGuidHash != state.LastWeaponGuid || clock >= state.NextSkillRefreshClock)
        {
            if (wGuidHash != state.LastWeaponGuid)
            {
                state.LastWeaponGuid = wGuidHash;
                state.CachedBranch = ResolveWeaponBranchFromSlot(em, world, new PrefabGUID(wGuidHash), slotEnt);
            }

            state.NextSkillRefreshClock = clock + 0.45;
            if (state.CachedBranch is not null and not BranchId.Fishing)
            {
                string charName = pc.Name.ToString();
                if (string.IsNullOrWhiteSpace(charName))
                    charName = user.CharacterName.ToString();

                state.CachedSpeedPct = Math.Clamp(
                    (float)Store.Instance.GetSkillValue(user.PlatformId, charName, state.CachedBranch.Value, SkillSlot.Fourth),
                    0f,
                    30f);
            }
            else
            {
                state.CachedSpeedPct = 0f;
            }
        }

        return Runtime.TryRead<Shapeshift>(em, charEnt, out var shift) && shift.IsShapeshifted ? 0f : state.CachedSpeedPct;
    }

    private static float ResolveClientSpeedPct(EntityManager em, World world, Entity localChar, double clock, ref BarState state)
    {
        int wGuidHash = 0;
        Entity slotEnt = Entity.Null;
        if (Runtime.TryRead<Equipment>(em, localChar, out var eq))
        {
            wGuidHash = eq.WeaponSlot.SlotId._Value;
            slotEnt = eq.WeaponSlot.SlotEntity._Entity;
        }

        if (wGuidHash != state.LastWeaponGuid || clock >= state.NextSkillRefreshClock)
        {
            if (wGuidHash != state.LastWeaponGuid)
            {
                state.LastWeaponGuid = wGuidHash;
                state.CachedBranch = ResolveWeaponBranchFromSlot(em, world, new PrefabGUID(wGuidHash), slotEnt);
            }

            state.NextSkillRefreshClock = clock + 0.50;
            state.CachedSpeedPct = state.CachedBranch is not null and not BranchId.Fishing
                ? Math.Clamp((float)Stations.GetClientWeaponSpeedPct(state.CachedBranch.Value), 0f, 30f)
                : 0f;
        }

        return Runtime.TryRead<Shapeshift>(em, localChar, out var shift) && shift.IsShapeshifted ? 0f : state.CachedSpeedPct;
    }

    private static BranchId? ResolveWeaponBranchFromSlot(EntityManager em, World world, PrefabGUID wGuid, Entity slotEnt)
    {
        if (wGuid._Value == 0)
            return BranchId.Unarmed;

        string wType = Runtime.Exists(em, slotEnt) && Runtime.TryRead<EquippableData>(em, slotEnt, out var eqData)
            ? eqData.WeaponType.ToString()
            : "None";

        string wName = Resolver.ResolvePrefabName(wGuid, world);
        return Branches.MapWeaponNameOrType(wType, wName);
    }
}
