using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Shared.Systems;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Hooks;

// ABILITY_CAST_AND_WEAPON_SPEED_HOOK
[HarmonyPatch(typeof(AbilityCastStarted_SpawnPrefabSystem_Server), nameof(AbilityCastStarted_SpawnPrefabSystem_Server.OnUpdate))]
public static class Angling
{
    public static ManualLogSource? Log { get; set; }
    private static readonly List<AbilityCastStartedEvent> CastBuffer = new(16);

    [HarmonyPostfix]
    public static void Postfix(AbilityCastStarted_SpawnPrefabSystem_Server __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance.__query_577032100_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            CastBuffer.Clear();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                var pcTi = Runtime.GetTypeIndex<PlayerCharacter>();
                for (int i = 0; i < entities.Length; i++)
                {
                    if (Runtime.TryRead<AbilityCastStartedEvent>(em, entities[i], out var ev)
                        && Runtime.Exists(em, ev.Character)
                        && em.HasComponentRaw(ev.Character, pcTi))
                    {
                        CastBuffer.Add(ev);
                    }
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            for (int i = 0; i < CastBuffer.Count; i++)
            {
                var ev = CastBuffer[i];
                if (!Resolver.TryBuildResolvedPlayer(em, world, ev.Character, out var player))
                    continue;

                string abName = Runtime.TryRead<PrefabGUID>(em, ev.Ability, out var abGuid)
                    ? Resolver.ResolvePrefabName(abGuid, world)
                    : string.Empty;

                string grpName = Runtime.TryRead<PrefabGUID>(em, ev.AbilityGroup, out var grpGuid)
                    ? Resolver.ResolvePrefabName(grpGuid, world)
                    : string.Empty;

                Combatant.SyncPlayerWeaponAttackSpeed(em, world, in player, ev.AbilityGroup, abName, grpName);
                Sorcerer.ApplySpellCooldownReduction(em, world, in player, ev.AbilityGroup, abName, grpName);
                Metamorph.ApplyShapeshiftCooldownAndXp(em, world, in player, ev.AbilityGroup, abName, grpName);

                bool isFishing = player.EquippedWeaponBranch == BranchId.Fishing
                              || abName.Contains("FishingPole", StringComparison.OrdinalIgnoreCase)
                              || abName.Contains("Fishing", StringComparison.OrdinalIgnoreCase);

                if (isFishing)
                    Fisherman.NotifyPlayerFishingAction(em, world, in player, ev.AbilityGroup);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Angling), ex.Message));
        }
    }
}

// INVENTORY_LOOT_AND_EQUIP_SYNC_HOOK
[HarmonyPatch(typeof(ReactToInventoryChangedSystem), nameof(ReactToInventoryChangedSystem.OnUpdate))]
public static class AnglingInventoryPatch
{
    [HarmonyPrefix]
    public static void Prefix(ReactToInventoryChangedSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance.__query_2096870026_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            var pending = new List<(Entity Owner, PrefabGUID Item, int Amount, InventoryChangedEventType Kind)>();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Runtime.TryRead<InventoryChangedEvent>(em, entities[i], out var ev))
                        continue;

                    if (Runtime.TryRead<InventoryConnection>(em, ev.InventoryEntity, out var conn) && Runtime.Has<PlayerCharacter>(em, conn.InventoryOwner))
                        pending.Add((conn.InventoryOwner, ev.Item, ev.Amount, ev.ChangeType));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            var syncedOwners = new HashSet<int>();
            for (int i = 0; i < pending.Count; i++)
            {
                var row = pending[i];
                if (syncedOwners.Add(row.Owner.Index) && Resolver.TryBuildResolvedPlayer(em, world, row.Owner, out var player))
                    Combatant.SyncPlayerWeaponAttackSpeed(em, world, in player, Entity.Null, string.Empty, string.Empty);

                if (row.Kind == InventoryChangedEventType.Obtained && row.Amount > 0)
                    Fisherman.TryProcessFishingLootObtained(em, world, row.Owner, row.Item, row.Amount);
            }
        }
        catch (Exception ex)
        {
            Angling.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(AnglingInventoryPatch), ex.Message));
        }
    }
}

// BUFF_MODIFICATION_HASTE_RESYNC_HOOKS
[HarmonyPatch(typeof(Apply_BuffModificationsSystem_Server), nameof(Apply_BuffModificationsSystem_Server.OnUpdate))]
public static class AnglingBuffApplyPatch
{
    [HarmonyPostfix]
    public static void Postfix(Apply_BuffModificationsSystem_Server __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
                Haste.TickServerWeaponSpeeds(__instance.EntityManager, world);
        }
        catch
        {
        }
    }
}

[HarmonyPatch(typeof(Destroy_BuffModificationsSystem_Server), nameof(Destroy_BuffModificationsSystem_Server.OnUpdate))]
public static class AnglingBuffDestroyPatch
{
    [HarmonyPostfix]
    public static void Postfix(Destroy_BuffModificationsSystem_Server __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
                Haste.TickServerWeaponSpeeds(__instance.EntityManager, world);
        }
        catch
        {
        }
    }
}

// FISHING_SPOT_PRESERVE_HOOK
[HarmonyPatch(typeof(LogEntityDestroySystem), nameof(LogEntityDestroySystem.OnUpdate))]
public static class AnglingSpotPatch
{
    private static readonly List<Entity> DestroyBuffer = new(64);

    [HarmonyPrefix]
    public static void Prefix(LogEntityDestroySystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            if (!Fisherman.HasActiveFishingWindow(Runtime.GetServerTime(world)))
                return;

            var query = __instance.__query_2067993818_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            DestroyBuffer.Clear();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                    DestroyBuffer.Add(entities[i]);
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            for (int i = 0; i < DestroyBuffer.Count; i++)
                Fisherman.TryPreserveFishingSpot(em, world, DestroyBuffer[i]);

            DestroyBuffer.Clear();
        }
        catch (Exception ex)
        {
            Angling.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(AnglingSpotPatch), ex.Message));
        }
    }
}
