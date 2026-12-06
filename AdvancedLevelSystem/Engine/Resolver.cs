using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public readonly record struct ResolvedPlayer(
    Entity CharacterEntity,
    Entity UserEntity,
    User UserData,
    ulong PlatformId,
    string CharacterName,
    string EquippedWeaponName,
    BranchId? EquippedWeaponBranch,
    float GearLevel);

public static class Resolver
{
    // CACHES
    private static readonly ConcurrentDictionary<int, string> PrefabNames = new();
    private static readonly Dictionary<string, PrefabGUID> ItemCatalog = new(StringComparer.OrdinalIgnoreCase);
    private static bool _itemCatalogBuilt;
    private static bool _spawnableNamesHydrated;

    // PREFAB_AND_ITEM_LOOKUP
    public static string ResolvePrefabName(PrefabGUID guid, World world)
    {
        int hash = guid._Value;
        if (hash == 0)
            return "Empty";

        if (PrefabNames.TryGetValue(hash, out string? cached))
            return cached;

        try
        {
            var ps = Runtime.GetPrefabSystem(world);
            if (ps != null)
            {
                var lookup = ps._PrefabLookupMap;
                if (lookup.IsCreated && lookup.GuidToEntityMap.IsCreated && lookup.GuidToEntityMap.ContainsKey(guid))
                {
                    string resolved = lookup.GetName(guid);
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        PrefabNames[hash] = resolved;
                        return resolved;
                    }
                }

                if (!_spawnableNamesHydrated)
                {
                    HydrateSpawnableNames(ps);
                    if (PrefabNames.TryGetValue(hash, out string? fromSpawnable))
                        return fromSpawnable;
                }


            }
        }
        catch
        {
        }

        return $"Prefab_{hash}";
    }

    private static void HydrateSpawnableNames(PrefabCollectionSystem ps)
    {
        try
        {
            var dict = ps._SpawnableNameToPrefabGuidDictionary;
            if (dict == null || dict.Count == 0)
                return;

            var enumerator = dict.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var cur = enumerator.Current;
                string? key = cur.Key;
                int h = cur.Value._Value;
                if (!string.IsNullOrEmpty(key) && h != 0)
                    PrefabNames.TryAdd(h, key);
            }

            if (PrefabNames.Count > 0)
                _spawnableNamesHydrated = true;
        }
        catch
        {
        }
    }

    public static bool TryFindItemPrefab(World world, string[] exactCandidates, string[] tokenFallbacks, out PrefabGUID foundGuid, out string foundName)
    {
        foundGuid = default;
        foundName = string.Empty;

        EnsureItemCatalog(world);
        if (ItemCatalog.Count == 0)
            return false;

        for (int i = 0; i < exactCandidates.Length; i++)
        {
            if (ItemCatalog.TryGetValue(exactCandidates[i], out var g))
            {
                foundGuid = g;
                foundName = exactCandidates[i];
                return true;
            }
        }

        for (int t = 0; t < tokenFallbacks.Length; t++)
        {
            string needle = tokenFallbacks[t];
            foreach (var kvp in ItemCatalog)
            {
                if (kvp.Key.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    && !kvp.Key.Contains("VBlood", StringComparison.OrdinalIgnoreCase)
                    && !kvp.Key.Contains("Debug", StringComparison.OrdinalIgnoreCase)
                    && !kvp.Key.Contains("Test", StringComparison.OrdinalIgnoreCase))
                {
                    foundGuid = kvp.Value;
                    foundName = kvp.Key;
                    return true;
                }
            }
        }

        return false;
    }

    private static void EnsureItemCatalog(World world)
    {
        if (_itemCatalogBuilt && ItemCatalog.Count > 0)
            return;

        try
        {
            var ps = Runtime.GetPrefabSystem(world);
            var gds = Runtime.GetGameDataSystem(world);
            if (ps == null || gds == null || !gds.ItemHashLookupMap.IsCreated)
                return;

            var dict = ps._SpawnableNameToPrefabGuidDictionary;
            if (dict == null || dict.Count == 0)
                return;

            var itemMap = gds.ItemHashLookupMap;
            var enumerator = dict.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var cur = enumerator.Current;
                string? key = cur.Key;
                var val = cur.Value;
                if (string.IsNullOrEmpty(key) || val._Value == 0)
                    continue;

                PrefabNames.TryAdd(val._Value, key);
                if (itemMap.ContainsKey(val))
                {
                    ItemCatalog[key] = val;
                    PrefabNames[val._Value] = key;
                }
            }

            if (ItemCatalog.Count > 0)
                _itemCatalogBuilt = true;
        }
        catch
        {
        }
    }

    // PLAYER_ATTRIBUTION
    public static bool TryResolvePlayerFromSource(
        EntityManager em,
        World world,
        Entity directSource,
        Entity explicitActor,
        out ResolvedPlayer player,
        out string abilityName,
        out string abilityGroupName)
    {
        player = default;
        abilityName = string.Empty;
        abilityGroupName = string.Empty;

        Entity current = directSource;
        Entity resolvedChar = Entity.Null;
        Span<int> visited = stackalloc int[10];
        int visitedCount = 0;

        for (int depth = 0; depth < 10 && Runtime.Exists(em, current); depth++)
        {
            bool seen = false;
            for (int v = 0; v < visitedCount; v++)
            {
                if (visited[v] == current.Index)
                {
                    seen = true;
                    break;
                }
            }
            if (seen)
                break;

            visited[visitedCount++] = current.Index;

            if (string.IsNullOrEmpty(abilityName) && Runtime.TryRead<AbilityOwner>(em, current, out var abOwner))
            {
                if (Runtime.TryRead<PrefabGUID>(em, abOwner.Ability._Entity, out var abG))
                    abilityName = ResolvePrefabName(abG, world);
                if (Runtime.TryRead<PrefabGUID>(em, abOwner.AbilityGroup._Entity, out var grpG))
                    abilityGroupName = ResolvePrefabName(grpG, world);
            }

            if (string.IsNullOrEmpty(abilityName) && Runtime.TryRead<PrefabGUID>(em, current, out var cGuid))
            {
                string cName = ResolvePrefabName(cGuid, world);
                if (cName.StartsWith("AB_", StringComparison.OrdinalIgnoreCase))
                    abilityName = cName;
            }

            if (Runtime.Has<PlayerCharacter>(em, current))
            {
                resolvedChar = current;
                break;
            }

            if (Runtime.TryRead<EntityOwner>(em, current, out var eo) && eo.Owner != Entity.Null && eo.Owner != current)
            {
                current = eo.Owner;
                continue;
            }

            if (Runtime.TryRead<Attach>(em, current, out var att) && att.Parent != Entity.Null && att.Parent != current)
            {
                current = att.Parent;
                continue;
            }

            break;
        }

        if (resolvedChar == Entity.Null && Runtime.Exists(em, explicitActor))
        {
            if (Runtime.Has<PlayerCharacter>(em, explicitActor))
                resolvedChar = explicitActor;
            else if (Runtime.TryRead<EntityOwner>(em, explicitActor, out var exEo) && Runtime.Has<PlayerCharacter>(em, exEo.Owner))
                resolvedChar = exEo.Owner;
        }

        return resolvedChar != Entity.Null && TryBuildResolvedPlayer(em, world, resolvedChar, out player);
    }

    public static bool TryBuildResolvedPlayer(EntityManager em, World world, Entity characterEntity, out ResolvedPlayer player)
    {
        player = default;
        if (!Runtime.TryRead<PlayerCharacter>(em, characterEntity, out var pc))
            return false;

        if (!Runtime.TryRead<User>(em, pc.UserEntity, out var user) || user.PlatformId == 0)
            return false;

        string charName = pc.Name.ToString();
        if (string.IsNullOrWhiteSpace(charName))
            charName = user.CharacterName.ToString();

        string weaponName = "Empty";
        string weaponTypeStr = "None";
        float gearLevel = 0f;
        if (Runtime.TryRead<Equipment>(em, characterEntity, out var eq))
        {
            gearLevel = MathF.Max(0f, eq.WeaponLevel._Value + eq.ArmorLevel._Value + eq.SpellLevel._Value);
            var wGuid = eq.WeaponSlot.SlotId;
            weaponName = ResolvePrefabName(wGuid, world);
            if (Runtime.TryRead<EquippableData>(em, eq.WeaponSlot.SlotEntity._Entity, out var eqData))
                weaponTypeStr = eqData.WeaponType.ToString();
        }

        var weaponBranch = Branches.MapWeaponNameOrType(weaponTypeStr, weaponName);
        player = new ResolvedPlayer(characterEntity, pc.UserEntity, user, user.PlatformId, charName, weaponName, weaponBranch, gearLevel);
        return true;
    }

    public static void Reset()
    {
        PrefabNames.Clear();
        ItemCatalog.Clear();
        _itemCatalogBuilt = false;
        _spawnableNamesHydrated = false;
    }
}
