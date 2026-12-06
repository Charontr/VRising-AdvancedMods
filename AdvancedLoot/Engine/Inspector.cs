using ProjectM;
using ProjectM.CastleBuilding;
using ProjectM.Shared;
using Unity.Entities;

namespace AdvancedLoot.Engine;

public enum ChestTier
{
    Standard = 0,
    Reinforced = 1,
    Golden = 2
}

public static class Inspector
{
    // WORLD_CHEST_FILTER
    public static bool IsWorldLootChest(EntityManager em, World world, Entity entity, out string prefabName)
    {
        prefabName = string.Empty;
        if (!Bridge.Exists(em, entity) ||
            Bridge.Has<Disabled>(em, entity) ||
            Bridge.Has<PlayerCharacter>(em, entity) ||
            Bridge.Has<CastleWorkstation>(em, entity) ||
            Bridge.Has<PlayerDeathContainer>(em, entity) ||
            Bridge.Has<ServantEquipment>(em, entity) ||
            Bridge.Has<UnitStats>(em, entity) ||
            Bridge.Has<Movement>(em, entity))
        {
            return false;
        }

        if (Bridge.TryRead<SpawnChainChild>(em, entity, out var scc) && !Bridge.Exists(em, scc.SpawnChain))
            return false;

        if (Bridge.TryRead<DestroyAfterTimeOnInventoryChange>(em, entity, out var datic) && datic.Triggered)
            return false;

        if (Bridge.TryRead<CastleHeartConnection>(em, entity, out var chc) && chc.CastleHeartEntity._Entity != Entity.Null)
            return false;

        if (Bridge.TryRead<EditableTileModel>(em, entity, out var etm) &&
            (etm.CanDismantle || etm.DismantleAbility._Value != 0 || etm.CanMoveAfterBuild))
        {
            return false;
        }

        Entity invEntity = ResolveInventoryEntity(em, entity);
        if (invEntity == Entity.Null || Bridge.Has<Disabled>(em, invEntity))
            return false;

        bool hasWorldLootMarker =
            Bridge.Has<DropInInventoryOnSpawn>(em, entity) ||
            HasSpawnDropTable(em, entity) ||
            Bridge.Has<ShrinkInventoryWhenWithdrawn>(em, entity) ||
            Bridge.Has<TransitionWhenInventoryIsEmpty>(em, entity) ||
            Bridge.Has<DestroyAfterTimeOnInventoryChange>(em, entity) ||
            Bridge.Has<DestroyWhenInventoryIsEmpty>(em, entity);

        if (!hasWorldLootMarker)
            return false;

        prefabName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, entity), world);
        if (string.IsNullOrEmpty(prefabName))
            return false;

        string u = prefabName.ToUpperInvariant();
        if (u.Contains("CASTLE_CONTAINER") || u.Contains("STASH_PLAYER") || u.Contains("PLAYER") ||
            u.Contains("SERVANT") || u.Contains("COFFIN") || u.Contains("TREASURY") ||
            u.Contains("CARRIAGE") || u.Contains("ANIMAL") || u.Contains("HORSE") ||
            u.Contains("WORKSTATION") || u.Contains("DEATH"))
        {
            return false;
        }

        return u.Contains("CHEST") || u.Contains("STASH") || u.Contains("LOCKBOX") ||
               u.Contains("SAFETYBOX") || u.Contains("TREASURE") || u.Contains("CONTAINER_WORLD") ||
               u.Contains("BOOKCASE") || u.Contains("CABINET");
    }

    private static bool HasSpawnDropTable(EntityManager em, Entity entity)
    {
        try
        {
            if (!Bridge.Has<DropTableBuffer>(em, entity))
                return false;

            var buf = em.GetBuffer<DropTableBuffer>(entity);
            for (int i = 0; i < buf.Length; i++)
                if (buf[i].DropTrigger == DropTriggerType.OnSpawnDropInInventory)
                    return true;
        }
        catch { }

        return false;
    }

    // CHEST_TIER_CLASSIFICATION
    public static ChestTier ClassifyChestTier(EntityManager em, World world, Entity chestEntity, string prefabName)
    {
        string u = prefabName.ToUpperInvariant();
        if (u.Contains("GOLD") || u.Contains("ORNATE") || u.Contains("SAFETYBOX") || u.Contains("FINE") || u.Contains("ROYAL") || u.Contains("RARE") || u.Contains("EPIC") || u.Contains("TREASURE"))
            return ChestTier.Golden;

        if (u.Contains("IRON") || u.Contains("LOCKBOX") || u.Contains("REINFORCED") || u.Contains("LARGE") || u.Contains("SILVER") || u.Contains("METAL"))
            return ChestTier.Reinforced;

        try
        {
            if (Bridge.Has<DropTableBuffer>(em, chestEntity))
            {
                var buf = em.GetBuffer<DropTableBuffer>(chestEntity);
                for (int i = 0; i < buf.Length; i++)
                {
                    string dt = Bridge.ResolvePrefabName(buf[i].DropTableGuid, world).ToUpperInvariant();
                    if (dt.Contains("GOLD") || dt.Contains("SAFETYBOX") || dt.Contains("TREASURE") || dt.Contains("RARE") || dt.Contains("EPIC"))
                        return ChestTier.Golden;
                    if (dt.Contains("REINFORCED") || dt.Contains("LOCKBOX") || dt.Contains("LARGE") || dt.Contains("IRON"))
                        return ChestTier.Reinforced;
                }
            }
        }
        catch { }

        return ChestTier.Standard;
    }

    // NATIVE_DROP_TABLE_BONUS
    public static bool TryAppendExtraGoldenDropRoll(EntityManager em, World world, Entity chestEntity)
    {
        try
        {
            if (!Bridge.Has<DropTableBuffer>(em, chestEntity))
                return false;

            var buf = em.GetBuffer<DropTableBuffer>(chestEntity);
            int bestIdx = -1;
            int bestScore = -1;

            for (int i = 0; i < buf.Length; i++)
            {
                if (buf[i].DropTrigger != DropTriggerType.OnSpawnDropInInventory || buf[i].DropTableGuid._Value == 0)
                    continue;

                string dt = Bridge.ResolvePrefabName(buf[i].DropTableGuid, world).ToUpperInvariant();
                int score = 10;
                if (dt.Contains("GOLD") || dt.Contains("EPIC") || dt.Contains("SAFETYBOX") || dt.Contains("TREASURE") || dt.Contains("RARE"))
                    score += 100;
                else if (dt.Contains("JEWEL") || dt.Contains("BOOK") || dt.Contains("RECIPE") || dt.Contains("SHATTERED"))
                    score += 60;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            if (bestIdx < 0)
                return false;

            DropTableBuffer extra = buf[bestIdx];
            buf.Add(extra);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void RemoveAppendedDropRoll(EntityManager em, Entity chestEntity)
    {
        try
        {
            if (!Bridge.Exists(em, chestEntity) || !Bridge.Has<DropTableBuffer>(em, chestEntity))
                return;

            var buf = em.GetBuffer<DropTableBuffer>(chestEntity);
            if (buf.Length > 1)
                buf.RemoveAt(buf.Length - 1);
        }
        catch { }
    }

    // INVENTORY_HELPERS
    public static Entity ResolveInventoryEntity(EntityManager em, Entity chestEntity)
    {
        if (Bridge.Has<InventoryBuffer>(em, chestEntity))
            return chestEntity;

        if (Bridge.Has<InventoryInstanceElement>(em, chestEntity))
        {
            var instances = em.GetBuffer<InventoryInstanceElement>(chestEntity);
            for (int i = 0; i < instances.Length; i++)
            {
                Entity ext = instances[i].ExternalInventoryEntity._Entity;
                if (Bridge.Exists(em, ext) && Bridge.Has<InventoryBuffer>(em, ext))
                    return ext;
            }
        }

        return Entity.Null;
    }

    public static bool TryGetSlotCounts(EntityManager em, Entity invEntity, out int occupied, out int totalSlots)
    {
        occupied = 0;
        totalSlots = 0;
        if (invEntity == Entity.Null || Bridge.Has<Disabled>(em, invEntity) || !Bridge.Has<InventoryBuffer>(em, invEntity))
            return false;

        var buf = em.GetBuffer<InventoryBuffer>(invEntity);
        totalSlots = buf.Length;
        for (int i = 0; i < totalSlots; i++)
            if (buf[i].Amount > 0 && buf[i].ItemType._Value != 0)
                occupied++;

        return totalSlots > 0;
    }
}
