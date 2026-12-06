using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.CastleBuilding;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedLevelSystem.Engine;

public static partial class Artisan
{
    // REWARD_AND_BONUS_EXECUTION
    private static void GrantStationCraftMastery(
        EntityManager em,
        World world,
        Entity stationEntity,
        Entity initiateUser,
        PrefabGUID recipeGuid,
        Entity stationInputInv,
        Entity stationOutputInv,
        bool isRefinement,
        bool isJewelOrForge,
        BranchId? forcedBranch = null)
    {
        if (!Runtime.Exists(em, stationEntity))
            return;

        bool isActorCraft = Runtime.Has<User>(em, stationEntity) || Runtime.Has<PlayerCharacter>(em, stationEntity);
        if (!isActorCraft && !Runtime.TryReadPosition(em, stationEntity, out _))
            return;

        string stationPrefabName = isActorCraft
            ? "CharacterCraft"
            : (Runtime.TryRead<PrefabGUID>(em, stationEntity, out var sGuid) ? Resolver.ResolvePrefabName(sGuid, world) : string.Empty);

        string recipeName = recipeGuid._Value != 0 ? Resolver.ResolvePrefabName(recipeGuid, world) : string.Empty;

        BranchId branch;
        if (forcedBranch.HasValue)
        {
            branch = forcedBranch.Value;
        }
        else if (!Branches.TryMapStationPrefab(stationPrefabName, recipeName, out branch))
        {
            return;
        }

        if (!TryResolveStationOwner(em, world, stationEntity, isActorCraft ? stationEntity : initiateUser, out var player))
            return;

        Entity anchorEntity = isActorCraft ? player.CharacterEntity : stationEntity;
        bool strictAnchor = !isActorCraft;

        float craftDuration = 6f;
        int totalIngredients = 4;
        string primaryOutName = string.Empty;
        List<RecipeRequirementBuffer>? reqs = null;
        List<RecipeOutputBuffer>? outs = null;

        var gds = Runtime.GetGameDataSystem(world);
        if (recipeGuid._Value != 0 && gds != null && gds.RecipeHashLookupMap.IsCreated &&
            gds.RecipeHashLookupMap.TryGetValue(recipeGuid, out var recData))
        {
            craftDuration = MathF.Max(1f, recData.CraftDuration);
            reqs = Runtime.ReadBuffer<RecipeRequirementBuffer>(em, recData.Entity);
            outs = Runtime.ReadBuffer<RecipeOutputBuffer>(em, recData.Entity);

            if (reqs is { Count: > 0 })
            {
                totalIngredients = 0;
                for (int r = 0; r < reqs.Count; r++)
                    totalIngredients += Math.Max(1, reqs[r].Amount);
            }

            if (outs is { Count: > 0 })
                primaryOutName = Resolver.ResolvePrefabName(outs[0].Guid, world);
        }

        var (_, refundPct, doublePct, catalystVal, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, branch);

        if (refundPct > 0.05 && reqs is { Count: > 0 })
            ApplyMaterialRefund(em, world, in player, branch, anchorEntity, stationInputInv, reqs, refundPct, strictAnchor);

        if (doublePct > 0.05 && Store.Instance.RollTrigger(doublePct))
            ApplyDoubleCraftProc(em, world, in player, anchorEntity, stationInputInv, stationOutputInv, reqs, outs, isJewelOrForge, strictAnchor);

        int catalystQty = Progression.ComputeGuaranteedCount(catalystVal, branch == BranchId.AncestralForge ? 2 : 1);
        if (catalystQty > 0 && (!isActorCraft || totalIngredients >= 8))
            ApplyStationCatalystBonus(em, world, in player, anchorEntity, stationInputInv, branch, reqs, catalystQty, strictAnchor);

        var profile = new CraftRecipeProfile(
            branch,
            stationPrefabName,
            recipeName,
            primaryOutName,
            craftDuration,
            totalIngredients,
            isRefinement,
            branch == BranchId.AncestralForge);

        double rawXp = Store.Instance.RollCraftXp(in profile, out string bonusTag);
        var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, branch, rawXp);
        Rewards.NotifyXpAndLevels(em, in player, anchorEntity, outcome, false, bonusTag, strictAnchor);
    }

    private static void ApplyMaterialRefund(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        BranchId branch,
        Entity stationEntity,
        Entity stationInputInv,
        List<RecipeRequirementBuffer> reqs,
        double refundPct,
        bool strictAnchor)
    {
        for (int i = 0; i < reqs.Count; i++)
        {
            var req = reqs[i];
            if (req.Guid._Value == 0 || req.Amount <= 0)
                continue;

            string rName = Resolver.ResolvePrefabName(req.Guid, world);
            if (!Reclamation.IsMaterialName(rName))
                continue;

            int pending = Store.Instance.ConsumeDeterministicSavings(player.PlatformId, branch, req.Guid._Value, req.Amount * (refundPct * 0.01));
            int saved = Math.Min(req.Amount, pending);
            if (pending > saved)
                Store.Instance.RefundUnclaimedSavings(player.PlatformId, branch, req.Guid._Value, pending - saved);
            if (saved <= 0)
                continue;

            if (Rewards.TryGrantStationOrPlayerItem(em, world, stationInputInv, player.CharacterEntity, req.Guid, saved))
            {
                string friendly = Texts.GetFriendlyItemName(rName);
                Rewards.EmitProcFloating(em, in player, stationEntity, string.Format(Texts.TurkishCulture, Texts.FloatMaterialRefund, saved, friendly), strictAnchor);
            }
            else
            {
                Store.Instance.RefundUnclaimedSavings(player.PlatformId, branch, req.Guid._Value, saved);
            }
        }
    }

    private static void ApplyDoubleCraftProc(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity stationEntity,
        Entity stationInputInv,
        Entity stationOutputInv,
        List<RecipeRequirementBuffer>? reqs,
        List<RecipeOutputBuffer>? outs,
        bool isJewelOrForge,
        bool strictAnchor)
    {
        if (!isJewelOrForge && outs is { Count: > 0 })
        {
            var firstOut = outs[0];
            string outName = Resolver.ResolvePrefabName(firstOut.Guid, world);
            if (firstOut.Guid._Value != 0 && firstOut.Amount > 0 &&
                !outName.Contains("Jewel", StringComparison.OrdinalIgnoreCase) &&
                !outName.Contains("Shattered", StringComparison.OrdinalIgnoreCase))
            {
                if (Rewards.TryGrantStationOrPlayerItem(em, world, stationOutputInv, player.CharacterEntity, firstOut.Guid, firstOut.Amount))
                {
                    string friendly = Texts.GetFriendlyItemName(outName);
                    string msg = string.Format(Texts.TurkishCulture, Texts.FloatDoubleCraft, firstOut.Amount, friendly);
                    Rewards.EmitProcFloating(em, in player, stationEntity, msg, strictAnchor);
                }
                return;
            }
        }

        if (Reclamation.TrySelect(em, world, reqs, out var material) &&
            Rewards.TryGrantStationOrPlayerItem(em, world, stationInputInv, player.CharacterEntity, material.Guid, material.Amount))
        {
            string friendly = Texts.GetFriendlyItemName(material.Name);
            string msg = string.Format(Texts.TurkishCulture, Texts.FloatMaterialRefund, material.Amount, friendly);
            Rewards.EmitProcFloating(em, in player, stationEntity, msg, strictAnchor);
        }
    }

    private static void ApplyStationCatalystBonus(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity stationEntity,
        Entity stationInputInv,
        BranchId branch,
        List<RecipeRequirementBuffer>? requirements,
        int qty,
        bool strictAnchor)
    {
        if (!Reclamation.TrySelect(em, world, requirements, out var material))
            return;

        int amount = Math.Min(qty, material.Amount);
        if (amount <= 0)
            return;
        if (Rewards.TryGrantStationOrPlayerItem(em, world, stationInputInv, player.CharacterEntity, material.Guid, amount))
        {
            string skillTitle = Texts.GetSubskillName(branch, SkillSlot.Fourth);
            string friendly = Texts.GetFriendlyItemName(material.Name);
            string msg = string.Format(Texts.TurkishCulture, Texts.FloatCraftMaterialReturn, skillTitle, amount, friendly);
            Rewards.EmitProcFloating(em, in player, stationEntity, msg, strictAnchor);
        }
    }

    // STATION_OWNER_AND_INVENTORY_HELPERS
    private static bool TryResolveStationAndBranch(
        EntityManager em,
        World world,
        Entity stationEntity,
        Entity initiateUser,
        PrefabGUID recipeGuid,
        out ResolvedPlayer player,
        out BranchId branch)
    {
        player = default;
        branch = default;

        bool isActor = Runtime.Has<User>(em, stationEntity) || Runtime.Has<PlayerCharacter>(em, stationEntity);
        string stName = isActor
            ? "CharacterCraft"
            : (Runtime.TryRead<PrefabGUID>(em, stationEntity, out var sGuid) ? Resolver.ResolvePrefabName(sGuid, world) : string.Empty);
        string recName = recipeGuid._Value != 0 ? Resolver.ResolvePrefabName(recipeGuid, world) : string.Empty;

        if (!Branches.TryMapStationPrefab(stName, recName, out branch))
            return false;

        return TryResolveStationOwner(em, world, stationEntity, isActor ? stationEntity : initiateUser, out player);
    }

    private static bool TryResolveStationOwner(
        EntityManager em,
        World world,
        Entity stationEntity,
        Entity initiateUser,
        out ResolvedPlayer player)
    {
        player = default;

        if (TryBuildFromUserOrChar(em, world, initiateUser, out player))
            return true;

        if (Runtime.TryRead<UserOwner>(em, stationEntity, out var directOwner) &&
            TryBuildFromUserOrChar(em, world, directOwner.Owner._Entity, out player))
        {
            return true;
        }

        if (Runtime.TryRead<CastleHeartConnection>(em, stationEntity, out var chc))
        {
            Entity heartEnt = chc.CastleHeartEntity._Entity;
            if (Runtime.TryRead<UserOwner>(em, heartEnt, out var heartOwner) &&
                TryBuildFromUserOrChar(em, world, heartOwner.Owner._Entity, out player))
            {
                return true;
            }

            if (Runtime.TryRead<CastleHeart>(em, heartEnt, out var heart) &&
                TryBuildFromUserOrChar(em, world, heart.LastUserOwner._Entity, out player))
            {
                return true;
            }
        }

        if (!_userQuery.IsEmptyIgnoreFilter)
        {
            bool hasStTeam = Runtime.TryRead<Team>(em, stationEntity, out var stTeam);
            bool hasStPos = Runtime.TryReadPosition(em, stationEntity, out float3 stPos);
            Entity bestChar = Entity.Null;
            float bestDistSq = float.MaxValue;

            var users = _userQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < users.Length; i++)
                {
                    if (!Runtime.TryRead<User>(em, users[i], out var u) || !u.IsConnected)
                        continue;

                    Entity cEnt = u.LocalCharacter._Entity;
                    if (!Runtime.Exists(em, cEnt))
                        continue;

                    if (hasStTeam && Runtime.TryRead<Team>(em, cEnt, out var cTeam) && !Team.IsAllies(stTeam, cTeam))
                        continue;

                    float dSq = 0f;
                    if (hasStPos && Runtime.TryReadPosition(em, cEnt, out float3 cPos))
                        dSq = math.distancesq(stPos.xz, cPos.xz);

                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestChar = cEnt;
                    }
                }
            }
            finally
            {
                if (users.IsCreated)
                    users.Dispose();
            }

            if (bestChar != Entity.Null && Resolver.TryBuildResolvedPlayer(em, world, bestChar, out player))
                return true;
        }

        return false;
    }

    private static bool TryBuildFromUserOrChar(EntityManager em, World world, Entity candidate, out ResolvedPlayer player)
    {
        player = default;
        if (!Runtime.Exists(em, candidate))
            return false;

        if (Runtime.Has<PlayerCharacter>(em, candidate))
            return Resolver.TryBuildResolvedPlayer(em, world, candidate, out player);

        if (Runtime.TryRead<User>(em, candidate, out var user) && user.PlatformId != 0)
        {
            Entity charEnt = user.LocalCharacter._Entity;
            if (Runtime.Exists(em, charEnt) && Resolver.TryBuildResolvedPlayer(em, world, charEnt, out player))
                return true;

            string name = user.CharacterName.ToString();
            player = new ResolvedPlayer(charEnt, candidate, user, user.PlatformId, name, "Empty", BranchId.Unarmed, 0f);
            return true;
        }

        return false;
    }
}
