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

public static partial class Orders
{
    private static bool IsFollowerCommand(string raw)
    {
        if (string.IsNullOrEmpty(raw) || (raw[0] != '.' && raw[0] != '!'))
            return false;

        string sub = Phrases.NormalizeForMatch(raw[1..]);
        return sub == "spirit" || sub.StartsWith("spirit ", StringComparison.Ordinal)
            || sub == "af" || sub.StartsWith("af ", StringComparison.Ordinal)
            || sub == "ruh" || sub.StartsWith("ruh ", StringComparison.Ordinal);
    }

    private static void ExecuteCommand(EntityManager em, World world, in PlayerActor player, string rawText)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return;

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        Vault.NormalizeSlots(profile);

        string body = rawText[1..].Trim();
        int firstSpace = body.IndexOf(' ');
        string argsPart = firstSpace >= 0 ? body[(firstSpace + 1)..].Trim() : string.Empty;

        if (string.IsNullOrEmpty(argsPart))
        {
            Summoner.ToggleSelectedOrActive(em, world, in player);
            return;
        }

        if (argsPart[0] == '!')
        {
            ExecuteUiPacket(em, world, in player, profile, argsPart[1..].Trim());
            return;
        }

        string[] parts = argsPart.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string verb = Phrases.NormalizeForMatch(parts[0]);

        switch (verb)
        {
            case "summon":
            case "cagir":
            case "spawn":
                if (parts.Length >= 2 && int.TryParse(parts[1], out int sNum))
                    Summoner.TrySummonSlot(em, world, in player, sNum - 1);
                else
                    Summoner.ToggleSelectedOrActive(em, world, in player);
                break;

            case "dismiss":
            case "gonder":
            case "geri":
                Summoner.DismissActiveSpirit(em, world, in player, false);
                break;

            case "stance":
            case "durus":
                Guardian.CycleStance(em, world, in player);
                break;

            case "focus":
            case "odak":
                Guardian.CommandFocusTargetUnderCursor(em, world, in player);
                break;

            case "release":
            case "sil":
                if (parts.Length >= 2 && int.TryParse(parts[1], out int delNum))
                    DeleteSpiritAtSlot(em, world, in player, profile, delNum - 1);
                break;

            case "lock":
            case "kilitle":
            case "kilit":
                if (parts.Length >= 2 && int.TryParse(parts[1], out int lockNum))
                    ToggleLockAtSlot(em, in player, profile, lockNum - 1, false);
                break;

            case "rename":
            case "isim":
            case "ad":
                if (parts.Length >= 3 && int.TryParse(parts[1], out int renNum))
                {
                    string custom = string.Join(" ", parts, 2, parts.Length - 2);
                    RenameSpiritAtSlot(em, in player, profile, renNum - 1, custom);
                }
                break;

            case "absorb":
            case "ozumse":
            case "fuzyon":
                if (parts.Length >= 3 && int.TryParse(parts[1], out int dstNum) && int.TryParse(parts[2], out int sacNum))
                    FuseSpirits(em, world, in player, profile, dstNum - 1, sacNum - 1);
                break;

            case "ascend":
            case "yukselis":
            case "prestij":
                int pSlot = parts.Length >= 2 && int.TryParse(parts[1], out int pNum) ? pNum - 1 : profile.SelectedSlotIndex;
                PrestigeSpiritAtSlot(em, in player, profile, pSlot);
                break;

            case "unequip":
            case "cikar":
                int uqSlot = parts.Length >= 2 && int.TryParse(parts[1], out int uNum) ? uNum - 1 : profile.SelectedSlotIndex;
                Armory.UnequipAllSpiritItems(em, world, in player, profile, uqSlot, false, false);
                SyncHudImmediate(em, player.PlatformId, profile, player.CharacterEntity);
                break;

            case "gear":
            case "ekipman":
                int eqSlot = parts.Length >= 2 && int.TryParse(parts[1], out int eqNum) ? eqNum - 1 : profile.SelectedSlotIndex;
                SendSpiritGearSummaryChat(em, world, in player, profile, eqSlot);
                break;

            case "duty":
            case "gorev":
            case "sefer":
                int dSlot = parts.Length >= 2 && int.TryParse(parts[1], out int dNum) ? dNum - 1 : profile.SelectedSlotIndex;
                string modeArg = parts.Length >= 3 ? parts[2] : string.Empty;
                HandleDutyChatCommand(em, world, in player, profile, dSlot, modeArg);
                break;

            case "evolve":
            case "evrim":
            case "kadim":
                int evSlot = parts.Length >= 2 && int.TryParse(parts[1], out int evNum) ? evNum - 1 : profile.SelectedSlotIndex;
                Expeditions.EvolveSpiritWithShards(em, in player, profile, evSlot);
                break;

            case "filter":
            case "filtre":
            case "yakala":
                Filters.HandleChatFilterCommand(em, in player, profile, parts);
                break;

            default:
                SendPoolChatList(em, in player, profile);
                break;
        }
    }

}
