using ProjectM;
using ProjectM.Shared;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedBosses.Engine;

public static class Sanctums
{
    // STATE
    private static World? _sweptWorld;
    private static EntityQuery _orphanQuery;
    private static bool _queryReady;

    // ORPHAN_CHEST_CLEANUP
    public static void PurgeOrphanChestsOnce(EntityManager em, World world)
    {
        if (_sweptWorld == world)
            return;

        if (_queryReady && _sweptWorld != null && _sweptWorld != world)
        {
            try { _orphanQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        if (!_queryReady)
        {
            _orphanQuery = Bridge.CreateQuery<InventoryInstanceElement, SpawnChainChild>(em);
            _queryReady = true;
        }

        _sweptWorld = world;
        if (_orphanQuery.IsEmptyIgnoreFilter)
            return;

        em.CompleteAllTrackedJobs();
        var entities = _orphanQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < entities.Length; i++)
            {
                Entity e = entities[i];
                if (!Bridge.Exists(em, e))
                    continue;

                if (Bridge.TryRead<SpawnChainChild>(em, e, out var scc) && !Bridge.Exists(em, scc.SpawnChain))
                    DestroyUtility.Destroy(em, e, DestroyDebugReason.TryRemoveBuff);
            }
        }
        catch
        {
        }
        finally
        {
            if (entities.IsCreated)
                entities.Dispose();
        }
    }

    public static void Reset()
    {
        if (_queryReady)
        {
            try { _orphanQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _sweptWorld = null;
    }
}
