using System;
using System.Collections.Generic;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Patches;

// INVENTORY_CHANGED_PATCH
[HarmonyPatch(typeof(ReactToInventoryChangedSystem), nameof(ReactToInventoryChangedSystem.OnUpdate))]
public static class Inventory
{
    [HarmonyPrefix]
    public static void Prefix(ReactToInventoryChangedSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value || !Settings.Instance.RecordInventoryChanges.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance.__query_2096870026_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Entities.TryRead<InventoryChangedEvent>(em, entities[i], out var ev))
                        continue;

                    Entity ownerEntity = Entity.Null;
                    if (Entities.TryRead<InventoryConnection>(em, ev.InventoryEntity, out var conn))
                        ownerEntity = conn.InventoryOwner;

                    var actorSnap = Attribution.BuildActorSnapshot(em, ownerEntity, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && actorSnap is not { IsPlayer: true })
                        continue;

                    string itemName = Worlds.ResolvePrefabName(ev.Item, world);
                    var recent = Correlation.GetRecentPlayerAction(ownerEntity, serverTime);

                    var invDetails = new InventoryDetails
                    {
                        ChangeType = ev.ChangeType.ToString(),
                        ItemGuid = ev.Item._Value,
                        ItemName = itemName,
                        Amount = ev.Amount,
                        InventoryEntityId = Entities.FormatEntity(ev.InventoryEntity),
                        CorrelatedAction = recent?.ActionType,
                        CorrelatedTargetGuid = recent?.TargetGuid,
                        CorrelatedTargetName = recent?.TargetName
                    };

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "INVENTORY_CHANGE",
                        SuggestedBranch = recent?.SuggestedBranch ?? "Envanter",
                        Actor = actorSnap,
                        Inventory = invDetails
                    });

                    if (ev.ChangeType == InventoryChangedEventType.Obtained && ev.Amount > 0)
                    {
                        string? corrLabel = recent != null ? $"{recent.ActionType}:{recent.TargetName}({recent.TargetGuid})" : null;
                        Recorder.Instance.Catalog.ObserveItemObtained(ev.Item._Value, itemName, ev.Amount, corrLabel);
                    }
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("InventoryChanged", ex);
        }
    }
}

// INTERACT_PICKUP_PATCH
[HarmonyPatch(typeof(ItemPickupSystem), nameof(ItemPickupSystem.OnUpdate))]
public static class ItemPickupPatch
{
    [HarmonyPrefix]
    public static void Prefix(ItemPickupSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    var interactEnt = entities[i];
                    Entity targetPickup = Entity.Null;
                    if (Entities.TryRead<SpellTarget>(em, interactEnt, out var st))
                        targetPickup = st.Target._Entity;

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, interactEnt, Entity.Null, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && actorSnap is not { IsPlayer: true })
                        continue;

                    var targetSnap = Attribution.BuildTargetSnapshot(em, targetPickup, world, true);
                    string branch = Attribution.SuggestSkillBranch(targetSnap);
                    if (branch == "Genel")
                        branch = "Bahçıvan";

                    int? pickupItemGuid = null;
                    string? pickupItemName = null;
                    int? pickupAmount = null;
                    if (Entities.TryRead<ItemPickup>(em, targetPickup, out var ip))
                    {
                        pickupItemGuid = ip.ItemId._Value;
                        pickupItemName = Worlds.ResolvePrefabName(ip.ItemId, world);
                        pickupAmount = ip.ItemAmount;
                    }

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "INTERACT_PICKUP",
                        SuggestedBranch = branch,
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        Extra = new()
                        {
                            ["pickupItemGuid"] = pickupItemGuid,
                            ["pickupItemName"] = pickupItemName,
                            ["pickupAmount"] = pickupAmount,
                            ["hasYieldResourcesOnPickup"] = Entities.Has<YieldResourcesOnPickup>(em, targetPickup)
                        }
                    });

                    Recorder.Instance.Catalog.ObserveTarget(targetSnap, branch, false, true, actorSnap, sourceChain);

                    if (actorSnap is { IsPlayer: true } && targetSnap != null)
                        Correlation.RecordPlayerAction(rootActor, "INTERACT_PICKUP", targetSnap.PrefabGuid, targetSnap.PrefabName, branch, serverTime);
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("ItemPickup", ex);
        }
    }
}

// EQUIPMENT_CHANGE_PATCH
[HarmonyPatch]
public static class EquipmentChangePatch
{
    [HarmonyPatch(typeof(EquipItemSystem), nameof(EquipItemSystem.OnUpdate))]
    [HarmonyPrefix]
    public static void EquipPrefix(EquipItemSystem __instance, out List<Entity>? __state)
    {
        __state = null;
        if (!Settings.Instance.Enabled.Value || !Worlds.IsServerWorld(__instance.World))
            return;

        if (!__instance._EventQuery.IsEmptyIgnoreFilter)
            __state = CollectCharacters(__instance.EntityManager, __instance._EventQuery);
    }

    [HarmonyPatch(typeof(EquipItemSystem), nameof(EquipItemSystem.OnUpdate))]
    [HarmonyPostfix]
    public static void EquipPostfix(EquipItemSystem __instance, List<Entity>? __state)
    {
        EmitEquipmentSnapshots(__instance.EntityManager, __instance.World, __state, "Equip");
    }

    [HarmonyPatch(typeof(EquipItemFromInventorySystem), nameof(EquipItemFromInventorySystem.OnUpdate))]
    [HarmonyPrefix]
    public static void EquipFromInventoryPrefix(EquipItemFromInventorySystem __instance, out List<Entity>? __state)
    {
        __state = null;
        if (!Settings.Instance.Enabled.Value || !Worlds.IsServerWorld(__instance.World))
            return;

        if (!__instance._Query.IsEmptyIgnoreFilter)
            __state = CollectCharacters(__instance.EntityManager, __instance._Query);
    }

    [HarmonyPatch(typeof(EquipItemFromInventorySystem), nameof(EquipItemFromInventorySystem.OnUpdate))]
    [HarmonyPostfix]
    public static void EquipFromInventoryPostfix(EquipItemFromInventorySystem __instance, List<Entity>? __state)
    {
        EmitEquipmentSnapshots(__instance.EntityManager, __instance.World, __state, "EquipFromInventory");
    }

    [HarmonyPatch(typeof(UnEquipItemSystem), nameof(UnEquipItemSystem.OnUpdate))]
    [HarmonyPrefix]
    public static void UnequipPrefix(UnEquipItemSystem __instance, out List<Entity>? __state)
    {
        __state = null;
        if (!Settings.Instance.Enabled.Value || !Worlds.IsServerWorld(__instance.World))
            return;

        if (!__instance._Query.IsEmptyIgnoreFilter)
            __state = CollectCharacters(__instance.EntityManager, __instance._Query);
    }

    [HarmonyPatch(typeof(UnEquipItemSystem), nameof(UnEquipItemSystem.OnUpdate))]
    [HarmonyPostfix]
    public static void UnequipPostfix(UnEquipItemSystem __instance, List<Entity>? __state)
    {
        EmitEquipmentSnapshots(__instance.EntityManager, __instance.World, __state, "Unequip");
    }

    private static List<Entity>? CollectCharacters(EntityManager em, EntityQuery query)
    {
        var evEntities = query.ToEntityArray(Allocator.Temp);
        try
        {
            if (evEntities.Length == 0)
                return null;

            var list = new List<Entity>(evEntities.Length);
            for (int i = 0; i < evEntities.Length; i++)
            {
                if (Entities.TryRead<FromCharacter>(em, evEntities[i], out var fc) && fc.Character != Entity.Null)
                    list.Add(fc.Character);
            }

            return list.Count > 0 ? list : null;
        }
        finally
        {
            if (evEntities.IsCreated)
                evEntities.Dispose();
        }
    }

    private static void EmitEquipmentSnapshots(EntityManager em, World world, List<Entity>? characters, string action)
    {
        if (characters == null || characters.Count == 0)
            return;

        try
        {
            double serverTime = Worlds.GetElapsedTime(world);
            for (int i = 0; i < characters.Count; i++)
            {
                var actor = Attribution.BuildActorSnapshot(em, characters[i], world, serverTime);
                if (actor == null)
                    continue;

                Recorder.Instance.Emit(new TelemetryEvent
                {
                    ServerTime = Math.Round(serverTime, 3),
                    World = world.Name,
                    EventType = "EQUIPMENT_CHANGE",
                    SuggestedBranch = "Ekipman",
                    Actor = actor,
                    EquipmentChange = new EquipmentDetails
                    {
                        Action = action,
                        WeaponGuid = actor.EquippedWeaponGuid,
                        WeaponName = actor.EquippedWeaponName,
                        ToolKind = actor.DetectedToolKind,
                        GrimoireGuid = actor.EquippedGrimoireGuid,
                        GrimoireName = actor.EquippedGrimoireName,
                        WeaponLevel = actor.WeaponLevel,
                        ArmorLevel = actor.ArmorLevel,
                        SpellLevel = actor.SpellLevel
                    }
                });
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("EquipmentChange", ex);
        }
    }
}
