using System;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using Unity.Collections;

namespace AdvancedAssist.Patches;

// ABILITY_CAST_PATCH
[HarmonyPatch(typeof(AbilityCastStarted_SpawnPrefabSystem_Server), nameof(AbilityCastStarted_SpawnPrefabSystem_Server.OnUpdate))]
public static class Abilities
{
    [HarmonyPrefix]
    public static void Prefix(AbilityCastStarted_SpawnPrefabSystem_Server __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance.__query_577032100_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Entities.TryRead<AbilityCastStartedEvent>(em, entities[i], out var ev))
                        continue;

                    bool isPlayer = Entities.Has<PlayerCharacter>(em, ev.Character);
                    if (Settings.Instance.PlayerRelatedOnly.Value && !isPlayer)
                        continue;

                    var abGuid = Entities.ReadPrefabGuid(em, ev.Ability);
                    var grpGuid = Entities.ReadPrefabGuid(em, ev.AbilityGroup);
                    string abName = Worlds.ResolvePrefabName(abGuid, world);
                    string grpName = Worlds.ResolvePrefabName(grpGuid, world);

                    if (isPlayer)
                        Correlation.RecordPlayerCast(ev.Character, abGuid._Value, abName, grpGuid._Value, grpName, serverTime);

                    var actor = Attribution.BuildActorSnapshot(em, ev.Character, world, serverTime);
                    Recorder.Instance.Catalog.ObserveAbilityCast(abGuid._Value, abName, grpGuid._Value, grpName, actor?.EquippedWeaponName);

                    if (!Settings.Instance.RecordAbilityCasts.Value)
                        continue;

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "ABILITY_CAST_START",
                        SuggestedBranch = Attribution.ClassifyAttackSource(abName, grpName, string.Empty),
                        Actor = actor,
                        AbilityCast = new AbilityCastDetails
                        {
                            AbilityGuid = abGuid._Value,
                            AbilityName = abName,
                            AbilityGroupGuid = grpGuid._Value,
                            AbilityGroupName = grpName,
                            WeaponAtCastGuid = actor?.EquippedWeaponGuid ?? 0,
                            WeaponAtCastName = actor?.EquippedWeaponName ?? "Empty"
                        }
                    });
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
            Recorder.Instance.RecordError("AbilityCast", ex);
        }
    }
}
