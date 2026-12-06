using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Hooks;

// CHAT_COMMAND_HOOK
[HarmonyPatch(typeof(ChatMessageSystem), nameof(ChatMessageSystem.OnUpdate))]
public static class Commands
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(ChatMessageSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance._ChatMessageQuery;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            var intercepted = new List<(Entity PacketEntity, Entity CharEntity, string Text)>();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    var e = entities[i];
                    if (!Runtime.TryRead<ChatMessageEvent>(em, e, out var msgEv))
                        continue;

                    if (!Runtime.TryRead<FromCharacter>(em, e, out var from))
                        continue;

                    string raw = msgEv.MessageText.ToString().Trim();
                    if (IsLevelCommand(raw))
                        intercepted.Add((e, from.Character, raw));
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
                if (Resolver.TryBuildResolvedPlayer(em, world, item.CharEntity, out var player))
                    HandleCommand(em, world, in player, item.Text);

                if (Runtime.Exists(em, item.PacketEntity))
                    em.DestroyEntity(item.PacketEntity);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Commands), ex.Message));
        }
    }

    private static bool IsLevelCommand(string text)
    {
        if (string.IsNullOrEmpty(text) || (text[0] != '!' && text[0] != '.'))
            return false;

        string lower = text[1..].ToLower(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"));
        return lower == "level" || lower.StartsWith("level ", StringComparison.Ordinal)
            || lower == "branches" || lower.StartsWith("branches ", StringComparison.Ordinal)
            || lower == "seviye" || lower.StartsWith("seviye ", StringComparison.Ordinal)
            || lower == "dallar" || lower.StartsWith("dallar ", StringComparison.Ordinal)
            || lower == "lvl" || lower.StartsWith("lvl ", StringComparison.Ordinal)
            || lower == "als" || lower.StartsWith("als ", StringComparison.Ordinal);
    }

    private static void HandleCommand(EntityManager em, World world, in ResolvedPlayer player, string rawText)
    {
        string body = rawText[1..].Trim();
        int spaceIdx = body.IndexOf(' ');
        string arg = spaceIdx >= 0 ? body[(spaceIdx + 1)..].Trim() : string.Empty;

        if (arg.StartsWith('!'))
        {
            HandleSilentUiAction(em, world, in player, arg[1..].Trim());
            return;
        }

        if (TryHandleActionSubcommand(em, world, in player, arg))
            return;

        if (string.IsNullOrEmpty(arg))
        {
            SendSummary(em, in player);
            return;
        }

        if (!Texts.TryFindBranchByTurkishQuery(arg, out var branch))
        {
            Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdBranchNotFound, arg));
            return;
        }

        var snap = Store.Instance.GetBranchSnapshot(player.PlatformId, player.CharacterName, branch);
        Rewards.SendSystemChat(em, player.UserData, string.Format(
            Texts.TurkishCulture,
            Texts.ChatCmdBranchTitle,
            Texts.GetBranchName(branch),
            snap.Level,
            Texts.FormatXp(snap.CurrentXp),
            snap.RequiredXp));

        for (int i = 0; i < Branches.SubskillCount; i++)
        {
            var slot = (SkillSlot)i;
            var sk = snap.Skills[i];
            Rewards.SendSystemChat(em, player.UserData, string.Format(
                Texts.TurkishCulture,
                Texts.ChatCmdSkillLine,
                Texts.GetSubskillName(branch, slot),
                sk.Level,
                Texts.FormatSkillValue(branch, slot, sk.Value)));
        }
    }

    private static void SendSummary(EntityManager em, in ResolvedPlayer player)
    {
        var active = Store.Instance.GetActiveBranchesSnapshot(player.PlatformId, player.CharacterName);
        Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdHeader, player.CharacterName));

        if (active.Count == 0)
        {
            Rewards.SendSystemChat(em, player.UserData, Texts.ChatCmdEmptyHint);
            return;
        }

        for (int i = 0; i < active.Count; i++)
        {
            var row = active[i];
            Rewards.SendSystemChat(em, player.UserData, string.Format(
                Texts.TurkishCulture,
                Texts.ChatCmdSummaryLine,
                Texts.GetBranchName(row.Branch),
                row.Level,
                Texts.FormatXp(row.CurrentXp),
                row.RequiredXp));
        }

        Rewards.SendSystemChat(em, player.UserData, Texts.ChatCmdFooterHint);
    }

    private static void HandleSilentUiAction(EntityManager em, World world, in ResolvedPlayer player, string actionBody)
    {
        string[] parts = actionBody.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return;

        string verb = parts[0].ToLowerInvariant();
        if (!TryResolveBranchArg(parts[1], out var branch))
            return;

        if (verb == "focus" && parts.Length >= 3 && int.TryParse(parts[2], out int slotIdx))
        {
            int after = Store.Instance.SetExplicitFocusedSlot(player.PlatformId, player.CharacterName, branch, slotIdx);
            string msg = after >= 0
                ? string.Format(Texts.TurkishCulture, Texts.FloatFocusSet, Texts.GetBranchName(branch), Texts.GetSubskillName(branch, (SkillSlot)after))
                : string.Format(Texts.TurkishCulture, Texts.FloatFocusCleared, Texts.GetBranchName(branch));
            Rewards.EmitProcFloating(em, in player, player.CharacterEntity, msg);
            return;
        }

        if (verb == "reset")
        {
            var res = Store.Instance.TryRedistributeBranch(em, world, player.CharacterEntity, player.PlatformId, player.CharacterName, branch, out int req, out int have);
            if (res == RedistributeResult.Success)
            {
                Combatant.SyncPlayerWeaponAttackSpeed(em, world, in player, Entity.Null, string.Empty, string.Empty);
                Metamorph.RefreshPlayerMovement(em, world, player.CharacterEntity);
                Rewards.EmitProcFloating(em, in player, player.CharacterEntity, string.Format(Texts.TurkishCulture, Texts.FloatBranchRedistributed, Texts.GetBranchName(branch), req));
            }
            else if (res == RedistributeResult.InsufficientEssence)
            {
                Rewards.EmitProcFloating(em, in player, player.CharacterEntity, string.Format(Texts.TurkishCulture, Texts.FloatInsufficientEssence, have, req));
            }
        }
    }

    private static bool TryHandleActionSubcommand(EntityManager em, World world, in ResolvedPlayer player, string arg)
    {
        if (string.IsNullOrWhiteSpace(arg))
            return false;

        string[] parts = arg.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return false;

        string cmd = Texts.FoldTurkish(parts[0]);
        if (cmd is "odak" or "focus")
        {
            if (parts.Length < 3 || !int.TryParse(parts[^1], out int slotHuman))
                return false;

            string branchQuery = string.Join(' ', parts[1..^1]);
            if (!TryResolveBranchArg(branchQuery, out var branch))
                return false;

            int after = Store.Instance.SetExplicitFocusedSlot(player.PlatformId, player.CharacterName, branch, slotHuman - 1);
            string focusLabel = after >= 0 ? Texts.GetSubskillName(branch, (SkillSlot)after) : global::AdvancedLevelSystem.Locale.Get("Yok");
            Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdFocusUpdated, Texts.GetBranchName(branch), focusLabel));
            return true;
        }

        if (cmd is "sifirla" or "dagit" or "reset")
        {
            string branchQuery = string.Join(' ', parts[1..]);
            if (!TryResolveBranchArg(branchQuery, out var branch))
                return false;

            var res = Store.Instance.TryRedistributeBranch(em, world, player.CharacterEntity, player.PlatformId, player.CharacterName, branch, out int req, out int have);
            if (res == RedistributeResult.Success)
            {
                Combatant.SyncPlayerWeaponAttackSpeed(em, world, in player, Entity.Null, string.Empty, string.Empty);
                Metamorph.RefreshPlayerMovement(em, world, player.CharacterEntity);
                Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdRedistributed, Texts.GetBranchName(branch), req));
            }
            else if (res == RedistributeResult.NoLevelsToReset)
            {
                Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdNeedLevel, Texts.GetBranchName(branch)));
            }
            else
            {
                Rewards.SendSystemChat(em, player.UserData, string.Format(Texts.TurkishCulture, Texts.ChatCmdNeedEssence, have, req));
            }

            return true;
        }

        return false;
    }

    private static bool TryResolveBranchArg(string token, out BranchId branch)
    {
        if (string.Equals(token, "Axe", StringComparison.OrdinalIgnoreCase))
        {
            branch = BranchId.Axes;
            return true;
        }

        if (Enum.TryParse(token, true, out branch))
            return true;

        return Texts.TryFindBranchByTurkishQuery(token, out branch);
    }
}
