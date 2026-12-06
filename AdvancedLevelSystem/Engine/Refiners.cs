using System;
using AdvancedLevelSystem.Domain;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Artisan
{
    // REFINEMENT_AND_SPECIAL_STATIONS_PULSE
    public static void TickRefinersAndSpecialStations(EntityManager em, World world)
    {
        double clockNow = Runtime.GetServerTime(world);
        if (clockNow - _lastRefineTickClock < 0.12)
            return;
        _lastRefineTickClock = clockNow;

        EnsureQueries(em, world);
        bool anyStation = !_refinerQuery.IsEmptyIgnoreFilter || !_forgeQuery.IsEmptyIgnoreFilter || !_fusionQuery.IsEmptyIgnoreFilter || !_jewelQuery.IsEmptyIgnoreFilter;
        if (!anyStation)
            return;

        double gameNow = Runtime.ReadGameServerTime(em, world);
        TickRefinementStations(em, world, gameNow);
        TickForgeAndJewelStations(em, world, clockNow);
    }

    private static void TickRefinementStations(EntityManager em, World world, double gameNow)
    {
        if (_refinerQuery.IsEmptyIgnoreFilter)
            return;

        var stations = _refinerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < stations.Length; i++)
            {
                Entity st = stations[i];
                if (!Runtime.TryRead<Refinementstation>(em, st, out var refiner))
                    continue;

                long key = PackEntity(st);
                ResolveRefinerInventories(em, st, in refiner, out Entity inInv, out Entity outInv);
                int curIn = SumInventoryAmounts(em, inInv);
                int curOut = SumInventoryAmounts(em, outInv);

                bool hasPrev = RefinerStates.TryGetValue(key, out var prev);
                bool cycleJustReset = false;

                if (hasPrev && prev.Status == RefinementStatus.Processing && prev.RecipeGuid._Value != 0)
                {
                    bool outputGrew = curOut > prev.PrevOutputTotal;
                    bool inputConsumed = curIn < prev.PrevInputTotal;
                    if (refiner.Status == RefinementStatus.Processing && refiner.CurrentRecipeGuid._Value == prev.RecipeGuid._Value)
                    {
                        if (refiner.RefiningStartTime > prev.AdjustedStartTime + 0.35 && (outputGrew || inputConsumed))
                        {
                            GrantStationCraftMastery(em, world, st, Entity.Null, prev.RecipeGuid, inInv, outInv, true, false);
                            curIn = SumInventoryAmounts(em, inInv);
                            curOut = SumInventoryAmounts(em, outInv);
                            cycleJustReset = true;
                        }
                    }
                    else
                    {
                        bool naturalStop = inputConsumed && refiner.Status is RefinementStatus.NoInput or RefinementStatus.OutputFull;
                        if (outputGrew || naturalStop)
                        {
                            GrantStationCraftMastery(em, world, st, Entity.Null, prev.RecipeGuid, inInv, outInv, true, false);
                            curIn = SumInventoryAmounts(em, inInv);
                            curOut = SumInventoryAmounts(em, outInv);
                        }
                    }
                }

                bool boostApplied = false;
                double appliedSpeed = 0.0;

                if (refiner.Status == RefinementStatus.Processing && refiner.CurrentRecipeGuid._Value != 0)
                {
                    bool isNewCycle = !hasPrev
                                   || cycleJustReset
                                   || prev.Status != RefinementStatus.Processing
                                   || prev.RecipeGuid._Value != refiner.CurrentRecipeGuid._Value
                                   || !prev.BoostApplied
                                   || refiner.RefiningStartTime > prev.AdjustedStartTime + 0.35;

                    if (TryResolveStationAndBranch(em, world, st, Entity.Null, refiner.CurrentRecipeGuid, out var player, out var branch))
                    {
                        double speedPct = GetEffectiveStationSpeedPct(em, in player, st, branch);
                        if (isNewCycle && speedPct > 0.05)
                        {
                            float baseDur = ResolveRecipeDuration(world, refiner.CurrentRecipeGuid);
                            float vanillaMult = ResolveVanillaStationSpeedMultiplier(em, world, st);
                            double vanillaDur = Math.Max(0.5, baseDur / Math.Max(0.1f, vanillaMult));
                            double rawElapsed = gameNow > 1.0 && refiner.RefiningStartTime > 1.0 && gameNow >= refiner.RefiningStartTime - 0.5 && gameNow - refiner.RefiningStartTime < vanillaDur
                                ? Math.Clamp(gameNow - refiner.RefiningStartTime, 0.0, vanillaDur * 0.94)
                                : 0.0;
                            double remVanilla = Math.Max(0.05, vanillaDur - rawElapsed);
                            double remTarget = remVanilla / (1.0 + speedPct * 0.01);
                            double shift = Math.Max(0.0, remVanilla - remTarget);
                            if (shift > 0.01)
                            {
                                refiner.RefiningStartTime -= shift;
                                Runtime.TryWrite(em, st, in refiner);
                            }

                            boostApplied = true;
                            appliedSpeed = speedPct;
                        }
                        else if (!isNewCycle && prev.BoostApplied && speedPct > prev.AppliedSpeedPct + 0.20)
                        {
                            float baseDur = ResolveRecipeDuration(world, refiner.CurrentRecipeGuid);
                            float vanillaMult = ResolveVanillaStationSpeedMultiplier(em, world, st);
                            double vanillaDur = Math.Max(0.5, baseDur / Math.Max(0.1f, vanillaMult));
                            double elapsedAdj = gameNow > 1.0 ? Math.Clamp(gameNow - refiner.RefiningStartTime, 0.0, vanillaDur * 0.96) : 0.0;
                            double remCurrent = Math.Max(0.05, vanillaDur - elapsedAdj);
                            double oldFactor = 1.0 + prev.AppliedSpeedPct * 0.01;
                            double newFactor = 1.0 + speedPct * 0.01;
                            double extraShift = Math.Max(0.0, remCurrent * (1.0 - oldFactor / newFactor));
                            if (extraShift > 0.01)
                            {
                                refiner.RefiningStartTime -= extraShift;
                                Runtime.TryWrite(em, st, in refiner);
                            }

                            boostApplied = true;
                            appliedSpeed = speedPct;
                        }
                        else if (!isNewCycle && prev.BoostApplied)
                        {
                            boostApplied = true;
                            appliedSpeed = prev.AppliedSpeedPct;
                        }
                    }
                }

                RefinerStates[key] = new TrackedRefinerState(
                    refiner.CurrentRecipeGuid,
                    refiner.RefiningStartTime,
                    refiner.Status,
                    curIn,
                    curOut,
                    boostApplied,
                    appliedSpeed);
            }
        }
        finally
        {
            if (stations.IsCreated)
                stations.Dispose();
        }
    }

    private static void TickForgeAndJewelStations(EntityManager em, World world, double now)
    {
        float jewelDt = _lastJewelBoostTime > 0.0 ? (float)Math.Clamp(now - _lastJewelBoostTime, 0.0, 0.25) : 0f;
        bool tickJewelSpeed = now - _lastJewelBoostTime >= 0.12;
        if (tickJewelSpeed)
            _lastJewelBoostTime = now;

        if (!_forgeQuery.IsEmptyIgnoreFilter)
        {
            var forges = _forgeQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < forges.Length; i++)
                {
                    Entity st = forges[i];
                    if (!Runtime.TryRead<Forge_Shared>(em, st, out var fg))
                        continue;

                    long key = PackEntity(st);
                    LastForgeStates.TryGetValue(key, out var prevState);
                    LastForgeStates[key] = fg.State;

                    if (prevState != ForgeState.Repairing && fg.State == ForgeState.Repairing &&
                        TryResolveStationOwner(em, world, st, Entity.Null, out var pStart))
                    {
                        double spd = GetEffectiveStationSpeedPct(em, in pStart, st, BranchId.AncestralForge);
                        if (spd > 0.05 && fg.RepairTime > 1f)
                        {
                            fg.RepairTime = MathF.Max(1f, fg.RepairTime / (1f + (float)(spd * 0.01)));
                            Runtime.TryWrite(em, st, in fg);
                        }
                    }
                    else if (prevState == ForgeState.Repairing && fg.State == ForgeState.Finished)
                    {
                        GrantStationCraftMastery(em, world, st, Entity.Null, default, Entity.Null, Entity.Null, false, true, BranchId.AncestralForge);
                    }
                }
            }
            finally
            {
                if (forges.IsCreated)
                    forges.Dispose();
            }
        }

        if (!_fusionQuery.IsEmptyIgnoreFilter)
        {
            var fusions = _fusionQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < fusions.Length; i++)
                {
                    Entity st = fusions[i];
                    if (!Runtime.TryRead<FusionForge_Shared>(em, st, out var ff))
                        continue;

                    long key = PackEntity(st);
                    LastFusionStates.TryGetValue(key, out var prev);
                    LastFusionStates[key] = ff.State;

                    if (prev == FusionForgeState.Processing_Fuse && ff.State == FusionForgeState.Finished)
                    {
                        var recGuid = ff.WeaponFuseRecipe._Value != 0 ? ff.WeaponFuseRecipe : ff.JewelFuseRecipe;
                        GrantStationCraftMastery(em, world, st, Entity.Null, recGuid, Entity.Null, Entity.Null, false, true, BranchId.AncestralForge);
                    }
                }
            }
            finally
            {
                if (fusions.IsCreated)
                    fusions.Dispose();
            }
        }

        if (!_jewelQuery.IsEmptyIgnoreFilter)
        {
            var jewels = _jewelQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < jewels.Length; i++)
                {
                    Entity st = jewels[i];
                    if (!Runtime.TryRead<JewelCraftingStation>(em, st, out var jc))
                        continue;

                    if (tickJewelSpeed && jewelDt > 0.001f && jc.ActiveRecipeGuid._Value != 0 && jc.CraftedItem._Entity == Entity.Null &&
                        jc.Status == CraftingStatus.Normal && TryResolveStationOwner(em, world, st, Entity.Null, out var jOwner))
                    {
                        double spd = GetEffectiveStationSpeedPct(em, in jOwner, st, BranchId.GemCutting);
                        if (spd > 0.05)
                        {
                            jc.CraftProgress += jewelDt * (float)(spd * 0.01);
                            Runtime.TryWrite(em, st, in jc);
                        }
                    }

                    long key = PackEntity(st);
                    if (jc.ActiveRecipeGuid._Value != 0)
                        LastJewelRecipes[key] = jc.ActiveRecipeGuid;
                    LastJewelRecipes.TryGetValue(key, out var jewelRecipe);
                    bool observedJewel = LastJewelCraftedEntities.TryGetValue(key, out var prevCrafted);
                    Entity curCrafted = jc.CraftedItem._Entity;
                    LastJewelCraftedEntities[key] = curCrafted;

                    if (observedJewel && prevCrafted == Entity.Null && curCrafted != Entity.Null && jewelRecipe._Value != 0)
                        GrantStationCraftMastery(em, world, st, Entity.Null, jewelRecipe, Entity.Null, Entity.Null, false, true, BranchId.GemCutting);
                }
            }
            finally
            {
                if (jewels.IsCreated)
                    jewels.Dispose();
            }
        }
    }

    private static void ResolveRefinerInventories(EntityManager em, Entity stationEntity, in Refinementstation refiner, out Entity inInv, out Entity outInv)
    {
        inInv = refiner.InputInventoryEntity._Entity;
        outInv = refiner.OutputInventoryEntity._Entity;
        if (Runtime.Exists(em, inInv) && Runtime.Exists(em, outInv))
            return;

        try
        {
            if (Runtime.Has<InventoryInstanceElement>(em, stationEntity))
            {
                var inst = em.GetBuffer<InventoryInstanceElement>(stationEntity);
                if (!Runtime.Exists(em, inInv) && inst.Length > 0)
                    inInv = inst[0].ExternalInventoryEntity._Entity;
                if (!Runtime.Exists(em, outInv) && inst.Length > 1)
                    outInv = inst[1].ExternalInventoryEntity._Entity;
            }
        }
        catch
        {
        }
    }

    private static int SumInventoryAmounts(EntityManager em, Entity inventoryEntity)
    {
        if (!Runtime.Exists(em, inventoryEntity))
            return 0;

        var items = Runtime.ReadBuffer<InventoryBuffer>(em, inventoryEntity);
        if (items == null || items.Count == 0)
            return 0;

        int sum = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].ItemType._Value != 0 && items[i].Amount > 0)
                sum += items[i].Amount;
        }

        return sum;
    }
}
