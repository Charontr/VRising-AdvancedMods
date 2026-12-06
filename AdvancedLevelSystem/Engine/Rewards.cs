using System;
using System.Collections.Concurrent;
using System.Text;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using AdvancedLevelSystem.Preferences;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
namespace AdvancedLevelSystem.Engine;
public static class Rewards
{
    // CATEGORY_COLORS
    private static readonly (float R, float G, float B) ColorGatherXp = (0.28f, 0.96f, 0.48f);
    private static readonly (float R, float G, float B) ColorWeaponXp = (1.00f, 0.62f, 0.18f);
    private static readonly (float R, float G, float B) ColorSpellXp = (0.76f, 0.42f, 1.00f);
    private static readonly (float R, float G, float B) ColorCraftXp = (0.34f, 0.90f, 0.86f);
    private static readonly (float R, float G, float B) ColorVBloodXp = (1.00f, 0.22f, 0.28f);
    private static readonly (float R, float G, float B) ColorBonusYield = (0.18f, 0.92f, 1.00f);
    private static readonly (float R, float G, float B) ColorBonusRareItem = (1.00f, 0.88f, 0.24f);
    private static readonly (float R, float G, float B) ColorLevelUp = (1.00f, 0.82f, 0.12f);
    private static readonly (float R, float G, float B) ColorSkillProc = (0.96f, 0.92f, 0.56f);
    // SUPPRESSION_TRACKER
    private static readonly ConcurrentDictionary<long, int> SuppressedGrants = new();
    private static long MakeGrantKey(int entityIndex, int itemGuid)
    {
        return ((long)entityIndex << 32) | (uint)itemGuid;
    }
    public static bool ConsumeSuppressedGrant(Entity ownerEntity, PrefabGUID itemGuid)
    {
        long key = MakeGrantKey(ownerEntity.Index, itemGuid._Value);
        while (SuppressedGrants.TryGetValue(key, out int count) && count > 0)
        {
            if (count == 1)
            {
                if (SuppressedGrants.TryRemove(key, out _))
                    return true;
            }
            else if (SuppressedGrants.TryUpdate(key, count - 1, count))
            {
                return true;
            }
        }
        return false;
    }
    // ITEM_DELIVERY
    public static bool TryGrantItem(EntityManager em, World world, Entity characterEntity, PrefabGUID itemGuid, int amount)
    {
        if (itemGuid._Value == 0 || amount <= 0 || !Runtime.Exists(em, characterEntity))
            return false;
        bool suppressed = false;
        bool success = false;
        try
        {
            var gds = Runtime.GetGameDataSystem(world);
            if (gds == null || !gds.ItemHashLookupMap.IsCreated || !gds.ItemHashLookupMap.ContainsKey(itemGuid))
                return false;
            if (Runtime.Has<PlayerCharacter>(em, characterEntity))
            {
                long key = MakeGrantKey(characterEntity.Index, itemGuid._Value);
                SuppressedGrants.AddOrUpdate(key, 1, static (_, c) => c + 1);
                suppressed = true;
            }
            var settings = AddItemSettings.Create(
                em,
                gds.ItemHashLookupMap,
                false,
                default,
                default,
                false,
                false,
                true,
                default);
            var resp = InventoryUtilitiesServer.TryAddItem(settings, characterEntity, itemGuid, amount);
            success = resp.Success;
            return success;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (suppressed && !success)
                ConsumeSuppressedGrant(characterEntity, itemGuid);
        }
    }
    public static bool TryGrantStationOrPlayerItem(
        EntityManager em,
        World world,
        Entity stationInventory,
        Entity fallbackPlayerChar,
        PrefabGUID itemGuid,
        int amount)
    {
        if (itemGuid._Value == 0 || amount <= 0)
            return false;

        if (Runtime.Exists(em, stationInventory))
        {
            try
            {
                var gds = Runtime.GetGameDataSystem(world);
                if (gds != null && gds.ItemHashLookupMap.IsCreated && gds.ItemHashLookupMap.ContainsKey(itemGuid))
                {
                    var stationSettings = AddItemSettings.Create(
                        em,
                        gds.ItemHashLookupMap,
                        false,
                        default,
                        default,
                        false,
                        false,
                        false,
                        default);

                    var resp = InventoryUtilitiesServer.TryAddItem(stationSettings, stationInventory, itemGuid, amount);
                    if (resp.Success)
                        return true;
                }
            }
            catch
            {
            }
        }

        return TryGrantItem(em, world, fallbackPlayerChar, itemGuid, amount);
    }

    // FLOATING_TEXT_EMITTERS
    public static void EmitBonusResourceFloating(
        EntityManager em,
        in ResolvedPlayer player,
        Entity targetOrigin,
        string itemPrefabName,
        int bonusAmount,
        bool isRareSecondary,
        bool strictWorldAnchor = false)
    {
        if (!Options.Instance.ShowBonusResourceFloatingText.Value || bonusAmount <= 0)
            return;

        bool hasPos = Runtime.TryReadPosition(em, targetOrigin, out float3 pos)
                   || (!strictWorldAnchor && Runtime.TryReadPosition(em, player.CharacterEntity, out pos));
        if (strictWorldAnchor && !hasPos)
            return;

        EmitBonusResourceFloatingAtPos(in player, pos, hasPos, itemPrefabName, bonusAmount, isRareSecondary, strictWorldAnchor);
    }

    public static void EmitBonusResourceFloatingAtPos(
        in ResolvedPlayer player,
        float3 pos,
        bool hasPos,
        string itemPrefabName,
        int bonusAmount,
        bool isRareSecondary,
        bool strictWorldAnchor = false)
    {
        if (!Options.Instance.ShowBonusResourceFloatingText.Value || bonusAmount <= 0)
            return;

        string friendly = Texts.GetFriendlyItemName(itemPrefabName);
        string label = string.Format(Texts.TurkishCulture, Texts.FloatBonusResource, bonusAmount, friendly);
        Channel.Instance?.Publish(player.PlatformId, pos.x, pos.y, pos.z, hasPos, isRareSecondary ? ColorBonusRareItem : ColorBonusYield, label, strictWorldAnchor);
    }

    public static void EmitProcFloating(
        EntityManager em,
        in ResolvedPlayer player,
        Entity targetOrigin,
        string text,
        bool strictWorldAnchor = false)
    {
        if (!Options.Instance.ShowProcFloatingText.Value || string.IsNullOrWhiteSpace(text))
            return;

        bool hasPos = Runtime.TryReadPosition(em, targetOrigin, out float3 pos)
                   || (!strictWorldAnchor && Runtime.TryReadPosition(em, player.CharacterEntity, out pos));
        if (strictWorldAnchor && !hasPos)
            return;

        Channel.Instance?.Publish(player.PlatformId, pos.x, pos.y, pos.z, hasPos, ColorSkillProc, text, strictWorldAnchor);
    }

    public static void NotifyXpAndLevels(
        EntityManager em,
        in ResolvedPlayer player,
        Entity eventOrigin,
        XpAwardOutcome outcome,
        bool isVBloodBonus = false,
        string? bonusTag = null,
        bool strictStationAnchor = false)
    {
        bool hasPos = Runtime.TryReadPosition(em, eventOrigin, out float3 pos)
                   || (!strictStationAnchor && Runtime.TryReadPosition(em, player.CharacterEntity, out pos));
        if (strictStationAnchor && !hasPos)
            return;

        float3 lvlPos = strictStationAnchor
            ? pos
            : (Runtime.TryReadPosition(em, player.CharacterEntity, out float3 pPos) ? pPos : pos);
        bool hasLvlPos = strictStationAnchor ? hasPos : (Runtime.Exists(em, player.CharacterEntity) || hasPos);

        NotifyXpAndLevelsAtPos(in player, pos, hasPos, lvlPos, hasLvlPos, outcome, isVBloodBonus, bonusTag, strictStationAnchor);
    }

    public static void NotifyXpAndLevelsAtPos(
        in ResolvedPlayer player,
        float3 xpPos,
        bool hasXpPos,
        float3 lvlPos,
        bool hasLvlPos,
        XpAwardOutcome outcome,
        bool isVBloodBonus = false,
        string? bonusTag = null,
        bool strictStationAnchor = false)
    {
        string branchLabel = Texts.GetBranchName(outcome.Branch);
        var category = Branches.GetCategory(outcome.Branch);

        if (Options.Instance.ShowXpFloatingText.Value)
        {
            bool hasSpecialCombatTag = !isVBloodBonus && !string.IsNullOrEmpty(bonusTag) && category is BranchCategory.Weapon or BranchCategory.Spell;
            var xpColor = isVBloodBonus
                ? ColorVBloodXp
                : hasSpecialCombatTag
                    ? ColorBonusRareItem
                    : category switch
                    {
                        BranchCategory.Gather => ColorGatherXp,
                        BranchCategory.Craft => ColorCraftXp,
                        BranchCategory.Spell => ColorSpellXp,
                        _ => ColorWeaponXp
                    };

            string xpText = isVBloodBonus
                ? string.Format(Texts.TurkishCulture, Texts.FloatVBloodXpGain, Texts.FormatXp(outcome.GrantedXp), branchLabel)
                : !string.IsNullOrEmpty(bonusTag)
                    ? string.Format(Texts.TurkishCulture, Texts.FloatTaggedXpGain, Texts.FormatXp(outcome.GrantedXp), branchLabel, bonusTag)
                    : string.Format(Texts.TurkishCulture, Texts.FloatXpGain, Texts.FormatXp(outcome.GrantedXp), branchLabel);

            Channel.Instance?.Publish(player.PlatformId, xpPos.x, xpPos.y, xpPos.z, hasXpPos, xpColor, xpText, strictStationAnchor);
        }

        if (Options.Instance.ShowLevelUpFloatingText.Value)
        {
            for (int i = 0; i < outcome.LevelUps.Count; i++)
            {
                var step = outcome.LevelUps[i];
                string rollsSummary = Texts.FormatAllSlotGains(step.SlotAddedValues);
                string lvlText = string.Format(Texts.TurkishCulture, Texts.FloatLevelUp, branchLabel, step.NewBranchLevel, rollsSummary);
                Channel.Instance?.Publish(player.PlatformId, lvlPos.x, lvlPos.y, lvlPos.z, hasLvlPos, ColorLevelUp, lvlText, strictStationAnchor);
            }

            if (outcome.ReachedFullMastery && outcome.LevelUps.Count > 0)
            {
                string maxText = string.Format(Texts.TurkishCulture, Texts.FloatMastered, branchLabel);
                Channel.Instance?.Publish(player.PlatformId, lvlPos.x, lvlPos.y, lvlPos.z, hasLvlPos, ColorLevelUp, maxText, strictStationAnchor);
            }
        }
    }

    // CHAT_DELIVERY_FOR_COMMANDS
    public static void SendSystemChat(EntityManager em, User user, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        try
        {
            string safe = TruncateUtf8Bytes(message, 470);
            var fixedMsg = new FixedString512Bytes(safe);
            ServerChatUtils.SendSystemMessageToClient(em, user, ref fixedMsg);
        }
        catch
        {
        }
    }

    private static string TruncateUtf8Bytes(string input, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(input) <= maxBytes)
            return input;

        var sb = new StringBuilder(input.Length);
        int used = 0;
        for (int i = 0; i < input.Length; i++)
        {
            int charBytes = Encoding.UTF8.GetByteCount(input.AsSpan(i, 1));
            if (used + charBytes > maxBytes)
                break;

            sb.Append(input[i]);
            used += charBytes;
        }

        return sb.ToString();
    }

    // BONUS_ITEM_TABLES
    public static bool TryResolveSecondaryGatherBonus(
        World world,
        BranchId branch,
        string nodePrefabName,
        string primaryYieldName,
        double secondSkillScore,
        out PrefabGUID bonusGuid,
        out string bonusName,
        out int bonusAmount)
    {
        bonusGuid = default;
        bonusName = string.Empty;
        int tierBonus = (int)Math.Floor(Math.Max(0.0, secondSkillScore) / 15.0);
        bonusAmount = 1 + tierBonus;
        string token = $"{nodePrefabName}|{primaryYieldName}".ToUpperInvariant();

        if (branch == BranchId.Lumberjack)
        {
            bonusAmount = Store.Instance.NextInt(1, 3) + tierBonus;
            if (token.Contains("CURSED", StringComparison.Ordinal) || token.Contains("GLOOM", StringComparison.Ordinal) || token.Contains("OAKVEIL", StringComparison.Ordinal))
            {
                if (Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_ReinforcedPlank", "Item_Ingredient_Plank" }, new[] { "ReinforcedPlank", "_Plank" }, out bonusGuid, out bonusName))
                    return true;
            }

            return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_Plank" }, new[] { "Ingredient_Plank", "_Plank" }, out bonusGuid, out bonusName);
        }

        if (branch == BranchId.Miner)
        {
            bonusAmount = Store.Instance.NextInt(2, 5) + tierBonus;
            if (token.Contains("SILVER", StringComparison.Ordinal) || token.Contains("GOLD", StringComparison.Ordinal))
                return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_GoldenJewelry", "Item_Ingredient_Mineral_GhostCrystal" }, new[] { "GoldenJewelry", "GhostCrystal" }, out bonusGuid, out bonusName);

            if (token.Contains("IRON", StringComparison.Ordinal))
                return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_Mineral_SilverOre", "Item_Ingredient_Mineral_Quartz" }, new[] { "SilverOre", "Mineral_Quartz" }, out bonusGuid, out bonusName);

            if (token.Contains("COPPER", StringComparison.Ordinal) || token.Contains("SULFUR", StringComparison.Ordinal) || token.Contains("SULPHUR", StringComparison.Ordinal) || token.Contains("QUARTZ", StringComparison.Ordinal))
                return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_Mineral_IronOre", "Item_Ingredient_Mineral_SulfurOre" }, new[] { "IronOre", "SulfurOre" }, out bonusGuid, out bonusName);

            return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_Mineral_CopperOre" }, new[] { "CopperOre" }, out bonusGuid, out bonusName);
        }

        if (branch == BranchId.Gardener)
        {
            bonusAmount = Store.Instance.NextInt(2, 4) + tierBonus;
            if (token.Contains("COTTON", StringComparison.Ordinal) || token.Contains("SUNFLOWER", StringComparison.Ordinal) || token.Contains("MOURNINGLILY", StringComparison.Ordinal) || token.Contains("HELLCLARION", StringComparison.Ordinal))
                return Resolver.TryFindItemPrefab(world, new[] { "Item_Ingredient_Plant_GhostShroom", "Item_Ingredient_Plant_SacredGrapes", "Item_Ingredient_Plant_PlagueBrier" }, new[] { "GhostShroom", "SacredGrapes", "PlagueBrier" }, out bonusGuid, out bonusName);

            string[][] tierOneHerbs =
            {
                new[] { "Item_Ingredient_Plant_BloodRose", "BloodRose" },
                new[] { "Item_Ingredient_Plant_FireBlossom", "FireBlossom" },
                new[] { "Item_Ingredient_Plant_SnowFlower", "SnowFlower" },
                new[] { "Item_Ingredient_Plant_MourningLily", "MourningLily" },
                new[] { "Item_Ingredient_Plant_Cotton", "Plant_Cotton" }
            };
            var pick = tierOneHerbs[Store.Instance.NextInt(0, tierOneHerbs.Length)];
            return Resolver.TryFindItemPrefab(world, new[] { pick[0] }, new[] { pick[1] }, out bonusGuid, out bonusName);
        }

        return false;
    }

    public static bool TryResolveFishingTreasure(World world, double treasureScore, out PrefabGUID treasureGuid, out string treasureName, out int amount)
    {
        int bonusStack = (int)Math.Floor(Math.Max(0.0, treasureScore) / 20.0);
        string[][] pool =
        {
            new[] { "Item_Fish_GoldenRiverBass", "GoldenRiverBass", "1" },
            new[] { "Item_Fish_SageFish", "SageFish", "1" },
            new[] { "Item_Fish_BloodSnapper", "BloodSnapper", "1" },
            new[] { "Item_Ingredient_Coin_Silver", "Coin_Silver", "8" },
            new[] { "Item_Ingredient_Book_Paper", "Book_Paper", "6" },
            new[] { "Item_Ingredient_Book_Scroll", "Book_Scroll", "4" },
            new[] { "Item_Ingredient_Book_Schematic", "Book_Schematic", "3" },
            new[] { "Item_Ingredient_RegularSapphire", "Sapphire", "1" },
            new[] { "Item_Ingredient_RegularRuby", "Ruby", "1" },
            new[] { "Item_Ingredient_RegularEmerald", "Emerald", "1" },
            new[] { "Item_Ingredient_RegularAmethyst", "Amethyst", "1" }
        };

        var entry = pool[Store.Instance.NextInt(0, pool.Length)];
        int baseAmt = int.TryParse(entry[2], out int parsed) ? parsed : 1;
        amount = baseAmt + (baseAmt > 1 ? bonusStack * 2 : bonusStack);
        return Resolver.TryFindItemPrefab(world, new[] { entry[0] }, new[] { entry[1] }, out treasureGuid, out treasureName);
    }
}
