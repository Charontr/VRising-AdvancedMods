using System;
using System.Collections.Generic;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static class Reclamation
{
    public readonly record struct Material(PrefabGUID Guid, int Amount, string Name);

    // RECIPE_BOUND_MATERIAL_SELECTION
    public static bool IsMaterialName(string name)
    {
        return !string.IsNullOrEmpty(name)
            && name.StartsWith("Item_Ingredient_", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("Shattered", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("Jewel", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("VBlood", StringComparison.OrdinalIgnoreCase);
    }

    public static bool TrySelect(EntityManager em, World world, List<RecipeRequirementBuffer>? requirements, out Material selected)
    {
        selected = default;
        if (requirements == null) return false;
        foreach (var requirement in requirements)
            Consider(em, world, requirement.Guid, requirement.Amount, ref selected);
        return selected.Amount > 0;
    }

    public static bool TrySelect(EntityManager em, World world, List<BlueprintRequirementBuffer>? requirements, out Material selected)
    {
        selected = default;
        if (requirements == null) return false;
        foreach (var requirement in requirements)
            Consider(em, world, requirement.PrefabGUID, requirement.Amount, ref selected);
        return selected.Amount > 0;
    }

    private static void Consider(EntityManager em, World world, PrefabGUID guid, int amount, ref Material selected)
    {
        if (guid._Value == 0 || amount <= selected.Amount) return;
        string name = Resolver.ResolvePrefabName(guid, world);
        if (!IsMaterialName(name)) return;
        var gameData = Runtime.GetGameDataSystem(world);
        if (gameData == null || !gameData.ItemHashLookupMap.IsCreated || !gameData.ItemHashLookupMap.ContainsKey(guid)) return;
        var prefabs = Runtime.GetPrefabSystem(world);
        if (prefabs != null && prefabs._PrefabGuidToEntityMap.IsCreated &&
            prefabs._PrefabGuidToEntityMap.TryGetValue(guid, out var prefab) &&
            Runtime.Has<EquippableData>(em, prefab)) return;
        selected = new Material(guid, amount, name);
    }
}
