using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Engine;
using BepInEx;
using HarmonyLib;
using ProjectM;
using ProjectM.CastleBuilding;
using ProjectM.UI;
using Stunlock.Core;
using Unity.Entities;
using UnityEngine;

namespace AdvancedLevelSystem.Hooks;

// CLIENT_REFINEMENT_STATION_UI_SYNC
[HarmonyPatch(typeof(RefinementstationSubMenuMapper), nameof(RefinementstationSubMenuMapper.OnUpdate))]
public static class Stations
{
    private sealed class SpeedSnapshot
    {
        public Dictionary<string, double> BranchSpeeds = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> WeaponSpeeds = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> FormSpeeds = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, double> FormCooldowns = new(StringComparer.OrdinalIgnoreCase);
        public double CavalryAgilityPct;
        public double SpiritCastleSpeedPct;
    }

    // ASYNC_CACHED_CLIENT_SPEED_SNAPSHOT
    private static SpeedSnapshot _snapshot = new();
    private static float _nextCacheRefreshUnscaled;
    private static DateTime _lastPlayersWriteUtc;
    private static DateTime _lastAfWriteUtc;
    private static int _refreshBusy;
    internal static double ActiveWorkstationSpeedPct;
    private static long _localPlatformId;

    internal static void SetLocalPlatformId(ulong id)
    {
        if (Interlocked.Exchange(ref _localPlatformId, unchecked((long)id)) != unchecked((long)id))
        {
            _lastPlayersWriteUtc = default;
            _lastAfWriteUtc = default;
            _nextCacheRefreshUnscaled = 0;
        }
    }

    internal static float GetClientFormSkill(BranchId branch, SkillSlot slot)
    {
        var snapshot = Volatile.Read(ref _snapshot);
        if (branch == BranchId.Cavalry && slot == SkillSlot.Second) return (float)snapshot.CavalryAgilityPct;
        bool speed = slot == (branch == BranchId.BearForm ? SkillSlot.Third : SkillSlot.First);
        var map = speed ? snapshot.FormSpeeds : snapshot.FormCooldowns;
        return map.TryGetValue(branch.ToString(), out double value) ? (float)value : 0f;
    }

    [HarmonyPostfix]
    public static void Postfix(RefinementstationSubMenuMapper __instance)
    {
        try
        {
            var menu = __instance._Menu;
            if (menu == null || menu.WasCollected || !menu.gameObject.activeInHierarchy)
                return;

            var prog = menu.RefinementProgress;
            if (prog == null || prog.WasCollected || prog.Progress == null || prog.Progress.WasCollected)
                return;

            var world = __instance.World;
            var em = __instance.EntityManager;
            Entity menuEnt = __instance._MenuEntity;
            if (!Runtime.Exists(em, menuEnt) || !Runtime.TryRead<RefinementstationSubMenuMapper.RefinementstationTarget>(em, menuEnt, out var target))
                return;

            Entity st = target.Target;
            if (!Runtime.Exists(em, st) || !Runtime.TryRead<Refinementstation>(em, st, out var refiner))
                return;
            if (refiner.Status != RefinementStatus.Processing || refiner.CurrentRecipeGuid._Value == 0)
                return;

            RefreshLocalSpeedCacheIfNeeded();
            double speedPct = ComputeClientStationSpeedPct(em, world, st, refiner.CurrentRecipeGuid);
            if (speedPct <= 0.05)
                return;

            float startFrac = (float)((speedPct * 0.01) / (1.0 + speedPct * 0.01));
            if (startFrac > 0.005f && startFrac < 0.95f)
            {
                float rawFill = prog.Progress.fillAmount;
                prog.Progress.fillAmount = Mathf.Clamp01((rawFill - startFrac) / (1f - startFrac));
            }
        }
        catch
        {
        }
    }

    internal static void RefreshLocalSpeedCacheIfNeeded()
    {
        float now = Time.unscaledTime;
        if (now < _nextCacheRefreshUnscaled)
            return;

        _nextCacheRefreshUnscaled = now + 2.5f;
        if (Interlocked.CompareExchange(ref _refreshBusy, 1, 0) != 0)
            return;

        string dataDir = Serverboot.ResolveSharedDataDirectory();
        string gameRoot = Paths.GameRootPath;
        string localId = unchecked((ulong)Interlocked.Read(ref _localPlatformId)).ToString(System.Globalization.CultureInfo.InvariantCulture);

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                var cur = Volatile.Read(ref _snapshot);
                Dictionary<string, double>? newBranchMap = null;
                Dictionary<string, double>? newWeaponMap = null;
                Dictionary<string, double>? newFormSpeeds = null;
                Dictionary<string, double>? newFormCooldowns = null;
                double newAgility = cur.CavalryAgilityPct;
                double newCastle = cur.SpiritCastleSpeedPct;
                bool changed = false;
                DateTime playersWrite = _lastPlayersWriteUtc;
                DateTime afWrite = _lastAfWriteUtc;

                string playersPath = Path.Combine(dataDir, "players.json");
                if (File.Exists(playersPath))
                {
                    DateTime wt = File.GetLastWriteTimeUtc(playersPath);
                    if (wt != _lastPlayersWriteUtc)
                    {
                        newBranchMap = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        newWeaponMap = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        newFormSpeeds = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        newFormCooldowns = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                        newAgility = 0;
                        using var fs = new FileStream(playersPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var doc = JsonDocument.Parse(fs);
                        if (doc.RootElement.TryGetProperty("Players", out var playersObj) && playersObj.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var playerProp in playersObj.EnumerateObject())
                            {
                                if (playerProp.Name != localId) continue;
                                if (!playerProp.Value.TryGetProperty("Branches", out var branchesObj) || branchesObj.ValueKind != JsonValueKind.Object)
                                    continue;
                                foreach (var bProp in branchesObj.EnumerateObject())
                                {
                                    if ((!bProp.Value.TryGetProperty("Skills", out var subsArr) && !bProp.Value.TryGetProperty("Subskills", out subsArr)) || subsArr.ValueKind != JsonValueKind.Array)
                                        continue;
                                    foreach (var sub in subsArr.EnumerateArray())
                                    {
                                        if (!sub.TryGetProperty("SlotIndex", out var si) || !sub.TryGetProperty("Value", out var val))
                                            continue;
                                        int slotIdx = si.GetInt32();
                                        double v = val.GetDouble();
                                        bool isForm = bProp.Name is "WolfForm" or "BearForm" or "RatForm" or "BatForm" or "Cavalry";
                                        if (isForm)
                                        {
                                            int speedSlot = bProp.Name == "BearForm" ? 2 : 0;
                                            int cooldownSlot = bProp.Name == "WolfForm" ? 1 : 3;
                                            if (slotIdx == speedSlot) newFormSpeeds[bProp.Name] = v;
                                            if (slotIdx == cooldownSlot && bProp.Name != "Cavalry") newFormCooldowns[bProp.Name] = v;
                                            if (bProp.Name == "Cavalry" && slotIdx == 1) newAgility = v;
                                        }
                                        if (slotIdx == 0 && (!newBranchMap.TryGetValue(bProp.Name, out double ex0) || v > ex0))
                                            newBranchMap[bProp.Name] = v;
                                        else if (slotIdx == 3 && (!newWeaponMap.TryGetValue(bProp.Name, out double ex3) || v > ex3))
                                            newWeaponMap[bProp.Name] = v;
                                    }
                                }
                            }
                        }

                        playersWrite = wt;
                        changed = true;
                    }
                }

                string afPath = Path.Combine(gameRoot, "BepInEx", "AdvancedCrossData", "af_state.json");
                if (File.Exists(afPath))
                {
                    DateTime awt = File.GetLastWriteTimeUtc(afPath);
                    if (awt != _lastAfWriteUtc)
                    {
                        using var fs = new FileStream(afPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                        using var doc = JsonDocument.Parse(fs);
                        double bestCastle = 0.0;
                        if (doc.RootElement.TryGetProperty("Players", out var pObj) && pObj.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var pp in pObj.EnumerateObject())
                            {
                                if (pp.Name != localId) continue;
                                if (pp.Value.TryGetProperty("CastleSpeedPct", out var csp))
                                    bestCastle = Math.Max(bestCastle, csp.GetDouble());
                            }
                        }

                        afWrite = awt;
                        newCastle = Math.Clamp(bestCastle, 0.0, 45.0);
                        changed = true;
                    }
                }

                if (changed && localId == unchecked((ulong)Interlocked.Read(ref _localPlatformId)).ToString(System.Globalization.CultureInfo.InvariantCulture))
                {
                    _lastPlayersWriteUtc = playersWrite;
                    _lastAfWriteUtc = afWrite;
                    Volatile.Write(ref _snapshot, new SpeedSnapshot
                    {
                        BranchSpeeds = newBranchMap ?? cur.BranchSpeeds,
                        WeaponSpeeds = newWeaponMap ?? cur.WeaponSpeeds,
                        FormSpeeds = newFormSpeeds ?? cur.FormSpeeds,
                        FormCooldowns = newFormCooldowns ?? cur.FormCooldowns,
                        CavalryAgilityPct = newAgility,
                        SpiritCastleSpeedPct = newCastle
                    });
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _refreshBusy, 0);
            }
        }, null);
    }

    internal static double ComputeClientStationSpeedPct(EntityManager em, World world, Entity stationEntity, PrefabGUID recipeGuid)
    {
        string stName = Runtime.TryRead<PrefabGUID>(em, stationEntity, out var sGuid) ? Resolver.ResolvePrefabName(sGuid, world) : string.Empty;
        string recName = recipeGuid._Value != 0 ? Resolver.ResolvePrefabName(recipeGuid, world) : string.Empty;
        if (!Branches.TryMapStationPrefab(stName, recName, out var branch))
            return 0.0;

        var snap = Volatile.Read(ref _snapshot);
        snap.BranchSpeeds.TryGetValue(branch.ToString(), out double speedPct);
        if (Runtime.Has<CastleHeartConnection>(em, stationEntity))
        {
            snap.BranchSpeeds.TryGetValue(nameof(BranchId.Construction), out double buildSpd);
            speedPct += buildSpd + snap.SpiritCastleSpeedPct;
        }

        return speedPct;
    }

    internal static double GetClientWeaponSpeedPct(BranchId branch)
    {
        var snap = Volatile.Read(ref _snapshot);
        return snap.WeaponSpeeds.TryGetValue(branch.ToString(), out double spd) ? spd : 0.0;
    }

    public static void Reset()
    {
        Volatile.Write(ref _snapshot, new SpeedSnapshot());
        Interlocked.Exchange(ref _localPlatformId, 0);
        ActiveWorkstationSpeedPct = 0.0;
        _nextCacheRefreshUnscaled = 0f;
        _lastPlayersWriteUtc = default;
        _lastAfWriteUtc = default;
    }
}

// CLIENT_WORKSTATION_MENU_TRACKER
[HarmonyPatch(typeof(WorkstationSubMenuMapper), nameof(WorkstationSubMenuMapper.OnUpdate))]
public static class StationWorkstations
{
    [HarmonyPrefix]
    public static void Prefix(WorkstationSubMenuMapper __instance)
    {
        Stations.ActiveWorkstationSpeedPct = 0.0;
        try
        {
            var menu = __instance._Menu;
            if (menu == null || menu.WasCollected || !menu.gameObject.activeInHierarchy)
                return;

            var em = __instance.EntityManager;
            Entity st = __instance.GetTargetWorkstationEntity();
            if (!Runtime.Exists(em, st))
                return;

            Stations.RefreshLocalSpeedCacheIfNeeded();
            Stations.ActiveWorkstationSpeedPct = Stations.ComputeClientStationSpeedPct(em, __instance.World, st, default);
        }
        catch
        {
        }
    }
}

// CLIENT_WORKSTATION_RECIPE_CARD_DURATION_SYNC
[HarmonyPatch(typeof(WorkstationRecipeGridSelectionEntry), nameof(WorkstationRecipeGridSelectionEntry.RefreshData))]
public static class StationRecipes
{
    [HarmonyPostfix]
    public static void Postfix(WorkstationRecipeGridSelectionEntry __0, WorkstationRecipeGridSelectionEntry.Data __1)
    {
        double speedPct = Stations.ActiveWorkstationSpeedPct;
        if (speedPct <= 0.05 || __0 == null || __0.WasCollected)
            return;

        try
        {
            float factor = 1f + (float)(speedPct * 0.01);
            if (!__1.IsActive && __1.CraftDuration > 0.1f && __0.TimeRemainingText != null && !__0.TimeRemainingText.WasCollected)
            {
                var tmp = __0.TimeRemainingText.Text;
                if (tmp != null && !tmp.WasCollected)
                    tmp.text = WorkstationRecipeGridSelectionEntry.GetTimeString(MathF.Max(0.1f, __1.CraftDuration / factor));
            }
            else if (__1.IsActive && __0.ProgressImage != null && !__0.ProgressImage.WasCollected)
            {
                float startFrac = 1f - (1f / factor);
                if (startFrac > 0.005f && startFrac < 0.95f)
                {
                    float raw = __0.ProgressImage.fillAmount;
                    __0.ProgressImage.fillAmount = Mathf.Clamp01((raw - startFrac) / (1f - startFrac));
                }
            }
        }
        catch
        {
        }
    }
}
