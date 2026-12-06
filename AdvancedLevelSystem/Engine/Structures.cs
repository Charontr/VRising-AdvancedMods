using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Tiles;
using Unity.Entities;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static unsafe partial class Runtime
{
    // STRUCTURE_ARCHETYPE_FILTER
    public static EntityQuery CreateStructureQuery(EntityManager em)
    {
        var desc = new EntityQueryDesc();
        var all = new Il2CppStructArray<ComponentType>(1);
        all[0] = new ComponentType(Il2CppType.Of<Translation>(), ComponentType.AccessMode.ReadOnly);
        desc.All = all;

        var any = new Il2CppStructArray<ComponentType>(2);
        any[0] = new ComponentType(Il2CppType.Of<EditableTileModel>(), ComponentType.AccessMode.ReadOnly);
        any[1] = new ComponentType(Il2CppType.Of<BlueprintData>(), ComponentType.AccessMode.ReadOnly);
        desc.Any = any;

        var none = new Il2CppStructArray<ComponentType>(4);
        none[0] = new ComponentType(Il2CppType.Of<StaticTileModel>(), ComponentType.AccessMode.ReadOnly);
        none[1] = new ComponentType(Il2CppType.Of<Prefab>(), ComponentType.AccessMode.ReadOnly);
        none[2] = new ComponentType(Il2CppType.Of<Disabled>(), ComponentType.AccessMode.ReadOnly);
        none[3] = new ComponentType(Il2CppType.Of<DestroyTag>(), ComponentType.AccessMode.ReadOnly);
        desc.None = none;

        var queries = new Il2CppReferenceArray<EntityQueryDesc>(1);
        queries[0] = desc;
        return em.CreateEntityQuery(queries);
    }

}
