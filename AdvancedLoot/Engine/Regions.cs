using System;
using System.Collections.Generic;
using ProjectM.Shared;
using ProjectM.Terrain;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedLoot.Engine;

public readonly record struct RegionPolygonCache(WorldRegionType Region, float2[] Vertices, float MinX, float MaxX, float MinY, float MaxY);

public static class Regions
{
    // STATE
    private static readonly List<RegionPolygonCache> Polygons = new(24);
    private static World? _cachedWorld;

    public static int PolygonCount => Polygons.Count;
    public static bool IsReady => Polygons.Count > 0;

    // CACHE_BUILD
    public static void EnsureInitialized(EntityManager em, World world)
    {
        if (_cachedWorld == world && Polygons.Count > 0)
            return;

        Polygons.Clear();
        _cachedWorld = world;

        try
        {
            var query = Bridge.CreateQuery<WorldRegionPolygon>(em);
            try
            {
                if (query.IsEmptyIgnoreFilter)
                    return;

                var entities = query.ToEntityArray(Allocator.Temp);
                try
                {
                    for (int i = 0; i < entities.Length; i++)
                    {
                        Entity polyEnt = entities[i];
                        if (!Bridge.TryRead<WorldRegionPolygon>(em, polyEnt, out var poly) || !Bridge.Has<WorldRegionPolygonVertex>(em, polyEnt))
                            continue;

                        var buf = em.GetBuffer<WorldRegionPolygonVertex>(polyEnt);
                        if (buf.Length < 3)
                            continue;

                        var verts = new float2[buf.Length];
                        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
                        for (int v = 0; v < buf.Length; v++)
                        {
                            float2 pt = buf[v].VertexPos;
                            verts[v] = pt;
                            if (pt.x < minX) minX = pt.x;
                            if (pt.x > maxX) maxX = pt.x;
                            if (pt.y < minY) minY = pt.y;
                            if (pt.y > maxY) maxY = pt.y;
                        }

                        Polygons.Add(new RegionPolygonCache(poly.WorldRegion, verts, minX, maxX, minY, maxY));
                    }
                }
                finally
                {
                    if (entities.IsCreated)
                        entities.Dispose();
                }
            }
            finally
            {
                query.Dispose();
            }
        }
        catch
        {
        }
    }

    // REGION_RESOLUTION
    public static WorldRegionType ResolveRegion(float3 worldPos)
    {
        float px = worldPos.x;
        float py = worldPos.z;

        for (int i = 0; i < Polygons.Count; i++)
        {
            var poly = Polygons[i];
            if (px < poly.MinX || px > poly.MaxX || py < poly.MinY || py > poly.MaxY)
                continue;

            if (PointInPolygon(px, py, poly.Vertices))
                return poly.Region;
        }

        return WorldRegionType.None;
    }

    public static int MapRegionToTier(WorldRegionType region)
    {
        return region switch
        {
            WorldRegionType.StartCave or WorldRegionType.FarbaneWoods => 1,
            WorldRegionType.DunleyFarmlands or WorldRegionType.HallowedMountains => 2,
            WorldRegionType.CursedForest or WorldRegionType.Gloomrot_South => 3,
            WorldRegionType.SilverlightHills or WorldRegionType.Gloomrot_North or WorldRegionType.RuinsOfMortium or WorldRegionType.Strongblade => 4,
            _ => 1
        };
    }

    public static int ResolveChestTierLevel(EntityManager em, World world, Entity chestEntity, float3 pos, out WorldRegionType region)
    {
        region = ResolveRegion(pos);
        int baseTier = MapRegionToTier(region);

        int tableHint = ReadDropTableTierHint(em, world, chestEntity);
        if (tableHint > 0)
        {
            if (region == WorldRegionType.None)
                return Math.Clamp(tableHint, 1, 4);

            if (Math.Abs(tableHint - baseTier) == 1)
                return Math.Clamp(tableHint, 1, 4);
        }

        return baseTier;
    }

    private static int ReadDropTableTierHint(EntityManager em, World world, Entity chestEntity)
    {
        try
        {
            if (!Bridge.Has<DropTableBuffer>(em, chestEntity))
                return 0;

            var buf = em.GetBuffer<DropTableBuffer>(chestEntity);
            for (int i = 0; i < buf.Length; i++)
            {
                string dtName = Bridge.ResolvePrefabName(buf[i].DropTableGuid, world);
                if (string.IsNullOrEmpty(dtName))
                    continue;

                string u = dtName.ToUpperInvariant();
                if (u.Contains("T04") || u.Contains("_T4") || u.Contains("MORTIUM") || u.Contains("SILVERLIGHT") || u.Contains("GLOOMROT_NORTH"))
                    return 4;
                if (u.Contains("T03") || u.Contains("_T3") || u.Contains("CURSED") || u.Contains("GLOOMROT"))
                    return 3;
                if (u.Contains("T02") || u.Contains("_T2") || u.Contains("DUNLEY") || u.Contains("FARMLANDS") || u.Contains("HALLOWED"))
                    return 2;
                if (u.Contains("T01") || u.Contains("_T1") || u.Contains("FARBANE") || u.Contains("BANDIT"))
                    return 1;
            }
        }
        catch
        {
        }

        return 0;
    }

    private static bool PointInPolygon(float px, float py, float2[] verts)
    {
        bool inside = false;
        int count = verts.Length;
        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            float xi = verts[i].x;
            float yi = verts[i].y;
            float xj = verts[j].x;
            float yj = verts[j].y;

            bool intersect = ((yi > py) != (yj > py)) &&
                             (px < (xj - xi) * (py - yi) / ((yj - yi) + 1e-6f) + xi);
            if (intersect)
                inside = !inside;
        }

        return inside;
    }

    public static void Reset()
    {
        Polygons.Clear();
        _cachedWorld = null;
    }
}
