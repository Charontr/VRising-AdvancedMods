using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Armory
{
    // CONSTANTS
    private const int BagInstanceStride = 1000;

    // PLAYER_BAG_SCANNER
    public static List<HudBagItemView> ReadPlayerBagItems(EntityManager em, World world, Entity playerChar)
    {
        var result = new List<HudBagItemView>(16);
        if (!Bridge.Exists(em, playerChar))
            return result;

        try
        {
            if (!Bridge.Has<InventoryInstanceElement>(em, playerChar))
                return result;

            var instances = em.GetBuffer<InventoryInstanceElement>(playerChar);
            for (int instIdx = 0; instIdx < instances.Length; instIdx++)
            {
                Entity invEntity = instances[instIdx].ExternalInventoryEntity._Entity;
                if (!Bridge.Exists(em, invEntity) || !Bridge.Has<InventoryBuffer>(em, invEntity))
                    continue;

                var buf = em.GetBuffer<InventoryBuffer>(invEntity);
                for (int slotIdx = 0; slotIdx < buf.Length; slotIdx++)
                {
                    var entry = buf[slotIdx];
                    if (entry.Amount <= 0 || entry.ItemType._Value == 0)
                        continue;

                    if (!Catalog.TryInspectItem(em, world, entry.ItemType, out var prof) || prof.IsShattered)
                        continue;

                    Entity itemEnt = entry.ItemEntity._Entity;
                    if (itemEnt != Entity.Null && Bridge.Has<ShatteredItem>(em, itemEnt))
                        continue;

                    int durPct = 100;
                    bool isBroken = false;
                    if (itemEnt != Entity.Null && Bridge.TryRead<Durability>(em, itemEnt, out var dur) && dur.MaxDurability > 0.5f)
                    {
                        durPct = Math.Clamp((int)MathF.Round((dur.Value / dur.MaxDurability) * 100f), 0, 100);
                        isBroken = dur.IsBroken || dur.Value <= 0.05f;
                    }

                    bool isLeg = itemEnt != Entity.Null &&
                                 (Bridge.Has<LegendaryItemInstance>(em, itemEnt) || Bridge.Has<LegendaryItemSpellModSetComponent>(em, itemEnt));
                    int statModCount = 0;
                    if (isLeg && itemEnt != Entity.Null && Bridge.TryRead<LegendaryItemSpellModSetComponent>(em, itemEnt, out var legComp))
                        statModCount = legComp.StatMods.Count;

                    float extraLegAtk = isLeg ? 1.2f + statModCount * 0.25f : 0f;

                    result.Add(new HudBagItemView
                    {
                        BagSlotIndex = instIdx * BagInstanceStride + slotIdx,
                        PrefabGuid = entry.ItemType._Value,
                        TargetSlot = prof.Slot,
                        DisplayName = prof.DisplayName,
                        GearLevel = prof.GearLevel,
                        DurabilityPercent = durPct,
                        IsBroken = isBroken,
                        IsLegendary = isLeg,
                        StatSummary = Catalog.FormatItemStatSummary(prof, isLeg, extraLegAtk)
                    });
                }
            }
        }
        catch
        {
        }

        return result;
    }

    // EQUIP_FROM_BAG
    public static bool EquipFromPlayerBag(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int spiritIdx,
        int compositeBagSlot,
        int expectedPrefabGuid)
    {
        if (spiritIdx < 0 || spiritIdx >= profile.Pool.Count || expectedPrefabGuid == 0)
            return false;

        var spirit = profile.Pool[spiritIdx];
        if (!TryLocateBagEntry(em, player.CharacterEntity, compositeBagSlot, expectedPrefabGuid, out int instIdx, out int rawSlot, out var bagEntry))
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgItemNotFoundInBag);
            return false;
        }

        var itemGuid = bagEntry.ItemType;
        if (!Catalog.TryInspectItem(em, world, itemGuid, out var itemProf))
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgItemNotEquippable);
            return false;
        }

        Entity liveItemEnt = bagEntry.ItemEntity._Entity;
        if (itemProf.IsShattered || (liveItemEnt != Entity.Null && Bridge.Has<ShatteredItem>(em, liveItemEnt)))
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgItemShatteredCannotEquip, itemProf.DisplayName));
            return false;
        }

        if (liveItemEnt != Entity.Null && Bridge.TryRead<Durability>(em, liveItemEnt, out var checkDur) &&
            (checkDur.IsBroken || (checkDur.MaxDurability > 0.5f && checkDur.Value <= 0.05f)))
        {
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgItemBrokenCannotEquip, itemProf.DisplayName));
            return false;
        }

        var capturedRecord = CaptureItemRecord(em, itemProf.Slot, itemGuid._Value, liveItemEnt);
        if (!RemoveSingleBagItem(em, player.CharacterEntity, instIdx, rawSlot, itemGuid))
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgItemNotFoundInBag);
            return false;
        }

        int existingIdx = spirit.Equipment.FindIndex(e => e.Slot == itemProf.Slot);
        if (existingIdx >= 0)
        {
            var prevRecord = spirit.Equipment[existingIdx];
            spirit.Equipment.RemoveAt(existingIdx);
            ReturnEquippedRecordToPlayer(em, world, player.CharacterEntity, prevRecord);
        }

        spirit.Equipment.Add(capturedRecord);
        RefreshActiveSpiritStatsIfNeeded(em, profile, spirit, player.PlatformId);
        Vault.Instance?.MarkDirty();

        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgItemEquipped, spirit.DisplayName, itemProf.DisplayName, SpiritRecord.GetEquipSlotLabel(itemProf.Slot)));
        return true;
    }

    // UNEQUIP_OPERATIONS
    public static bool UnequipSlotToPlayerBag(EntityManager em, World world, in PlayerActor player, PlayerSoulProfile profile, int spiritIdx, SpiritEquipSlot slot, bool silent = false)
    {
        if (spiritIdx < 0 || spiritIdx >= profile.Pool.Count)
            return false;

        var spirit = profile.Pool[spiritIdx];
        int foundIdx = spirit.Equipment.FindIndex(e => e.Slot == slot);
        if (foundIdx < 0)
            return false;

        var rec = spirit.Equipment[foundIdx];
        spirit.Equipment.RemoveAt(foundIdx);
        ReturnEquippedRecordToPlayer(em, world, player.CharacterEntity, rec);

        RefreshActiveSpiritStatsIfNeeded(em, profile, spirit, player.PlatformId);
        Vault.Instance?.MarkDirty();

        if (!silent)
        {
            string name = Catalog.TryInspectItem(em, world, new PrefabGUID(rec.PrefabGuid), out var p)
                ? p.DisplayName
                : SpiritRecord.GetEquipSlotLabel(slot);
            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(Phrases.Turkish, Phrases.MsgItemUnequipped, name, spirit.DisplayName));
        }

        return true;
    }

    public static int UnequipAllSpiritItems(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        int spiritIdx,
        bool isSpiritRemoval,
        bool silent = false)
    {
        if (spiritIdx < 0 || spiritIdx >= profile.Pool.Count)
            return 0;

        var spirit = profile.Pool[spiritIdx];
        int count = spirit.Equipment.Count;
        if (count == 0)
        {
            if (!silent && !isSpiritRemoval)
                Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgNoEquippedItems, spirit.DisplayName));
            return 0;
        }

        for (int i = 0; i < spirit.Equipment.Count; i++)
            ReturnEquippedRecordToPlayer(em, world, player.CharacterEntity, spirit.Equipment[i]);

        spirit.Equipment.Clear();
        if (!isSpiritRemoval)
            RefreshActiveSpiritStatsIfNeeded(em, profile, spirit, player.PlatformId);

        Vault.Instance?.MarkDirty();

        if (!silent)
        {
            string fmt = isSpiritRemoval ? Phrases.MsgGearReturnedOnRemove : Phrases.MsgAllItemsUnequipped;
            Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, fmt, spirit.DisplayName, count));
        }

        return count;
    }

    // ITEM_RECORD_PERSISTENCE
    private static EquippedItemRecord CaptureItemRecord(EntityManager em, SpiritEquipSlot slot, int prefabGuid, Entity itemEntity)
    {
        var rec = new EquippedItemRecord
        {
            Slot = slot,
            PrefabGuid = prefabGuid
        };

        if (itemEntity == Entity.Null || !Bridge.Exists(em, itemEntity))
            return rec;

        if (Bridge.TryRead<Durability>(em, itemEntity, out var dur) && dur.MaxDurability > 0.5f)
        {
            rec.Durability = dur.Value;
            rec.MaxDurability = dur.MaxDurability;
        }

        if (Bridge.TryRead<LegendaryItemInstance>(em, itemEntity, out var legInst))
        {
            rec.IsLegendary = true;
            rec.LegendaryTier = legInst.TierIndex;
        }

        if (Bridge.TryRead<LegendaryItemSpellModSetComponent>(em, itemEntity, out var legMods))
        {
            rec.IsLegendary = true;
            Outfitter.CopySpellModSetToList(in legMods.StatMods, rec.StatMods);
            Outfitter.CopySpellModSetToList(in legMods.AbilityMods0, rec.AbilityMods0);
            Outfitter.CopySpellModSetToList(in legMods.AbilityMods1, rec.AbilityMods1);
        }

        if (Bridge.TryRead<SpellModSetComponent>(em, itemEntity, out var spellComp))
            Outfitter.CopySpellModSetToList(in spellComp.SpellMods, rec.SpellMods);

        return rec;
    }

    private static void ReturnEquippedRecordToPlayer(EntityManager em, World world, Entity playerChar, EquippedItemRecord rec)
    {
        if (rec.PrefabGuid == 0 || !Bridge.Exists(em, playerChar))
            return;

        try
        {
            var gds = Bridge.GetGameDataSystem(world);
            if (gds == null || !gds.ItemHashLookupMap.IsCreated)
                return;

            var guid = new PrefabGUID(rec.PrefabGuid);
            if (!gds.ItemHashLookupMap.ContainsKey(guid))
                return;

            var settings = AddItemSettings.Create(em, gds.ItemHashLookupMap, false, default, default, false, false, true, default);
            var resp = InventoryUtilitiesServer.TryAddItem(settings, playerChar, guid, 1);
            Entity created = resp.NewEntity;
            if (created == Entity.Null || !Bridge.Exists(em, created))
                return;

            if (rec.Durability >= 0f && Bridge.TryRead<Durability>(em, created, out var dur))
            {
                dur.Value = Math.Clamp(rec.Durability, 1f, dur.MaxDurability > 0.5f ? dur.MaxDurability : rec.MaxDurability);
                dur.IsBroken = false;
                Bridge.TryWrite(em, created, in dur);
            }

            if (rec.IsLegendary && Bridge.TryRead<LegendaryItemInstance>(em, created, out var legInst))
            {
                legInst.TierIndex = rec.LegendaryTier;
                Bridge.TryWrite(em, created, in legInst);
            }

            if (rec.IsLegendary && (rec.StatMods.Count > 0 || rec.AbilityMods0.Count > 0 || rec.AbilityMods1.Count > 0) &&
                Bridge.TryRead<LegendaryItemSpellModSetComponent>(em, created, out var legSet))
            {
                Outfitter.WriteListToSpellModSet(rec.StatMods, ref legSet.StatMods);
                Outfitter.WriteListToSpellModSet(rec.AbilityMods0, ref legSet.AbilityMods0);
                Outfitter.WriteListToSpellModSet(rec.AbilityMods1, ref legSet.AbilityMods1);
                Bridge.TryWrite(em, created, in legSet);
            }

            if (rec.SpellMods.Count > 0 && Bridge.TryRead<SpellModSetComponent>(em, created, out var smComp))
            {
                Outfitter.WriteListToSpellModSet(rec.SpellMods, ref smComp.SpellMods);
                Bridge.TryWrite(em, created, in smComp);
            }
        }
        catch
        {
        }
    }

    // BAG_LOOKUP_AND_REMOVAL
    private static bool TryLocateBagEntry(EntityManager em, Entity playerChar, int compositeBagSlot, int expectedGuid, out int foundInstIdx, out int foundSlotIdx, out InventoryBuffer entry)
    {
        foundInstIdx = 0;
        foundSlotIdx = 0;
        entry = default;

        try
        {
            if (!Bridge.Has<InventoryInstanceElement>(em, playerChar))
                return false;

            var instances = em.GetBuffer<InventoryInstanceElement>(playerChar);
            int prefInst = Math.Max(0, compositeBagSlot / BagInstanceStride);
            int prefSlot = Math.Max(0, compositeBagSlot % BagInstanceStride);

            if (prefInst < instances.Length)
            {
                Entity invEnt = instances[prefInst].ExternalInventoryEntity._Entity;
                if (Bridge.Exists(em, invEnt) && Bridge.Has<InventoryBuffer>(em, invEnt))
                {
                    var buf = em.GetBuffer<InventoryBuffer>(invEnt);
                    if (prefSlot < buf.Length && buf[prefSlot].Amount > 0 && buf[prefSlot].ItemType._Value == expectedGuid)
                    {
                        foundInstIdx = prefInst;
                        foundSlotIdx = prefSlot;
                        entry = buf[prefSlot];
                        return true;
                    }
                }
            }

            for (int inst = 0; inst < instances.Length; inst++)
            {
                Entity invEnt = instances[inst].ExternalInventoryEntity._Entity;
                if (!Bridge.Exists(em, invEnt) || !Bridge.Has<InventoryBuffer>(em, invEnt))
                    continue;

                var buf = em.GetBuffer<InventoryBuffer>(invEnt);
                for (int s = 0; s < buf.Length; s++)
                {
                    if (buf[s].Amount > 0 && buf[s].ItemType._Value == expectedGuid)
                    {
                        foundInstIdx = inst;
                        foundSlotIdx = s;
                        entry = buf[s];
                        return true;
                    }
                }
            }
        }
        catch
        {
        }

        return false;
    }

    private static bool RemoveSingleBagItem(EntityManager em, Entity playerChar, int instIdx, int rawSlot, PrefabGUID itemGuid)
    {
        try
        {
            if (instIdx == 0 && InventoryUtilitiesServer.TryRemoveItemAtIndex(em, playerChar, itemGuid, 1, rawSlot, true))
                return true;

            return InventoryUtilitiesServer.TryRemoveItemFromInventories(em, playerChar, itemGuid, 1);
        }
        catch
        {
            return false;
        }
    }

    private static void RefreshActiveSpiritStatsIfNeeded(EntityManager em, PlayerSoulProfile profile, SpiritRecord spirit, ulong platformId)
    {
        if (Summoner.TryGetActiveSession(platformId, out var sess) && sess.SpiritId == spirit.Id && Bridge.Exists(em, sess.SpiritEntity))
            Summoner.ApplySpiritStatsToEntity(em, profile, spirit, sess);
    }
}
