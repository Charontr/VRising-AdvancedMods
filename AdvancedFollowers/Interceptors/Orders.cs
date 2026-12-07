using System;
using System.Collections.Generic;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Network;
using ProjectM.Shared;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

// CHAT_AND_NETWORK_ACTION_ROUTER
[HarmonyPatch(typeof(ChatMessageSystem), nameof(ChatMessageSystem.OnUpdate))]
public static partial class Orders
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(ChatMessageSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._ChatMessageQuery;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            var intercepted = new List<(Entity Packet, Entity CharEntity, string Text)>();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity pkt = entities[i];
                    if (!Bridge.TryRead<ChatMessageEvent>(em, pkt, out var msgEv))
                        continue;

                    if (!Bridge.TryRead<FromCharacter>(em, pkt, out var from))
                        continue;

                    string text = msgEv.MessageText.ToString().Trim();
                    if (IsFollowerCommand(text))
                        intercepted.Add((pkt, from.Character, text));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            for (int i = 0; i < intercepted.Count; i++)
            {
                var item = intercepted[i];
                if (Bridge.TryResolvePlayer(em, item.CharEntity, out var player))
                    ExecuteCommand(em, world, in player, item.Text);

                if (Bridge.Exists(em, item.Packet))
                    em.DestroyEntity(item.Packet);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Orders), ex.Message));
        }
    }

    private static void ExecuteUiPacket(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        string cmd)
    {
        string[] tokens = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
            return;

        string op = tokens[0].ToLowerInvariant();
        switch (op)
        {
            case "cargo":
                if (tokens.Length >= 3) Cargoes.Collect(em, world, in player, profile, tokens[1], tokens[2]);
                break;
            case "duty_stop":
                if (tokens.Length >= 2)
                {
                    int slot = profile.Pool.FindIndex(s => s.Id == tokens[1]);
                    if (slot >= 0) Expeditions.AssignSpiritDuty(em, world, in player, profile, slot, SpiritDutyKind.None);
                }
                break;
            case "sync":
                SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                break;

            case "toggle":
                Summoner.ToggleSelectedOrActive(em, world, in player);
                break;

            case "select":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int selSlot) && selSlot >= 1 && selSlot <= profile.Pool.Count)
                {
                    profile.SelectedSlotIndex = selSlot - 1;
                    Vault.Instance?.MarkDirty();
                    SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                }
                break;

            case "summon":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int sumSlot))
                    Summoner.TrySummonSlot(em, world, in player, sumSlot - 1);
                break;

            case "stance":
                Guardian.CycleStance(em, world, in player);
                break;

            case "stance_set":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int stVal))
                {
                    profile.Stance = (CombatStance)Math.Clamp(stVal, 0, 2);
                    if (Summoner.TryGetActiveSession(player.PlatformId, out var sess) && Bridge.Exists(em, sess.SpiritEntity))
                        Guardian.ApplyStanceToSpirit(em, sess.SpiritEntity, player.CharacterEntity, profile.Stance);
                    Vault.Instance?.MarkDirty();
                    SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                }
                break;

            case "focus":
                Guardian.CommandFocusTargetUnderCursor(em, world, in player);
                break;

            case "lock":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int lkSlot))
                    ToggleLockAtSlot(em, in player, profile, lkSlot - 1, true);
                break;

            case "delete":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int rmSlot))
                    DeleteSpiritAtSlot(em, world, in player, profile, rmSlot - 1);
                break;

            case "fuse":
                if (tokens.Length >= 3 && int.TryParse(tokens[1], out int dst) && int.TryParse(tokens[2], out int sac))
                    FuseSpirits(em, world, in player, profile, dst - 1, sac - 1);
                break;

            case "prestige":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int prSlot))
                    PrestigeSpiritAtSlot(em, in player, profile, prSlot - 1);
                break;

            case "rename":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int rnSlot))
                {
                    string newName = tokens.Length >= 3 ? string.Join(" ", tokens, 2, tokens.Length - 2) : string.Empty;
                    RenameSpiritAtSlot(em, in player, profile, rnSlot - 1, newName);
                }
                break;

            case "equip":
                if (tokens.Length >= 4 &&
                    int.TryParse(tokens[1], out int eqSpiritSlot) &&
                    int.TryParse(tokens[2], out int bagCompositeSlot) &&
                    int.TryParse(tokens[3], out int expectedGuid))
                {
                    Armory.EquipFromPlayerBag(em, world, in player, profile, eqSpiritSlot - 1, bagCompositeSlot, expectedGuid);
                    SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                }
                break;

            case "unequip":
                if (tokens.Length >= 3 &&
                    int.TryParse(tokens[1], out int uqSpiritSlot) &&
                    int.TryParse(tokens[2], out int rawEquipSlot) &&
                    Enum.IsDefined(typeof(SpiritEquipSlot), rawEquipSlot))
                {
                    Armory.UnequipSlotToPlayerBag(em, world, in player, profile, uqSpiritSlot - 1, (SpiritEquipSlot)rawEquipSlot, false);
                    SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                }
                break;

            case "unequip_all":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int uaSpiritSlot))
                {
                    Armory.UnequipAllSpiritItems(em, world, in player, profile, uaSpiritSlot - 1, false, false);
                    SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                }
                break;

            case "duty_cycle":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int dcSlot))
                    CycleSpiritDutyAtSlot(em, world, in player, profile, dcSlot - 1);
                break;

            case "evolve":
                if (tokens.Length >= 2 && int.TryParse(tokens[1], out int evUiSlot))
                    Expeditions.EvolveSpiritWithShards(em, in player, profile, evUiSlot - 1);
                break;

            case "cap":
                Filters.HandleUiFilterAction(em, in player, profile, tokens);
                break;
        }
    }

}

// UNIT_SPAWNER_REACT_HOOK
[HarmonyPatch(typeof(UnitSpawnerReactSystem), nameof(UnitSpawnerReactSystem.OnUpdate))]
public static class SpawnCompletionPatch
{
    [HarmonyPrefix]
    public static void Prefix(UnitSpawnerReactSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                    Summoner.TryCompleteSpawnCallback(em, world, entities[i]);
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Orders.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(SpawnCompletionPatch), ex.Message));
        }
    }
}

// LOCAL_SERVER_LAUNCH_SYNC_HOOK
[HarmonyPatch(typeof(StunProcess_PInvoke), nameof(StunProcess_PInvoke.Start))]
public static class LocalServerLaunchPatch
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(string fileName)
    {
        if (!string.IsNullOrEmpty(fileName) && fileName.Contains("VRisingServer", StringComparison.OrdinalIgnoreCase))
            Bridge.SyncPluginToLocalServer(Log);
    }
}
