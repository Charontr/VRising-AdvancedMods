using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Auras
{
    // HARVEST_AND_LOOT_BLESSINGS
    private static void ProcessPlayerHarvestNodeHit(
        EntityManager em,
        World world,
        Entity evEntity,
        StatChangeEvent ev,
        in PlayerActor player,
        SpiritRecord spirit,
        SynergySummaryState syn,
        MaterialCategory mat)
    {
        float extraNodeDmgPct = 0f;
        float synBoost = syn.HasPackInstinct ? 15f : 0f;
        int gearScore = Summoner.TryGetActiveSession(player.PlatformId, out var aSess)
            ? (int)MathF.Round(aSess.GearSummary.TotalGearLevel)
            : 0;

        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            int bid = spirit.BlessingIds[b];
            var (p, s) = Blessings.GetScaledValues(bid, gearScore, spirit.PrestigeStars);

            if (bid == (int)BlessingKind.MinerBounty && (mat == MaterialCategory.Mineral || mat == MaterialCategory.MassiveResource))
            {
                extraNodeDmgPct += s * 0.01f;
                if (RollPercent(p + synBoost))
                    TryGrantNodeYieldSample(em, world, player, ev.Entity, 2, 4);
            }
            else if (bid == (int)BlessingKind.LumberjackEdge && mat == MaterialCategory.Wood)
            {
                extraNodeDmgPct += s * 0.01f;
                if (RollPercent(p + synBoost))
                    TryGrantNodeYieldSample(em, world, player, ev.Entity, 3, 5);
            }
            else if (bid == (int)BlessingKind.HerbalistEssence && mat == MaterialCategory.Vegetation)
            {
                if (RollPercent(p + synBoost))
                    TryGrantNodeYieldSample(em, world, player, ev.Entity, 2, Math.Max(3, (int)MathF.Round(s)));
            }
        }

        if (extraNodeDmgPct > 0.01f)
        {
            float extra = MathF.Abs(ev.Change) * extraNodeDmgPct;
            ev.Change -= extra;
            ev.OriginalChange -= extra;
            Bridge.TryWrite(em, evEntity, in ev);
        }
    }

    public static void ProcessKillLootBlessing(EntityManager em, World world, in PlayerActor player, SpiritRecord spirit)
    {
        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            if (spirit.BlessingIds[b] != (int)BlessingKind.TreasureSense)
                continue;

            int gearScore = Summoner.TryGetActiveSession(player.PlatformId, out var aSess)
                ? (int)MathF.Round(aSess.GearSummary.TotalGearLevel)
                : 0;
            var (p, s) = Blessings.GetScaledValues(spirit.BlessingIds[b], gearScore, spirit.PrestigeStars);
            if (!RollPercent(p))
                return;

            int qty = Math.Max(4, (int)MathF.Round(s));
            string[] candidates = { "Item_Ingredient_BloodEssence_T01", "Item_Ingredient_Coin_Copper", "Item_Ingredient_Coin_Silver" };
            string chosenName;
            lock (Rng)
            {
                chosenName = candidates[Rng.Next(candidates.Length)];
            }

            if (TryFindItemGuidByName(world, chosenName, out var guid))
                TryAddItemToPlayer(em, world, player.CharacterEntity, guid, qty);
        }
    }

}
