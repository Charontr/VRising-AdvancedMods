using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using ProjectM;
using Stunlock.Core;
using Stunlock.Localization;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Cargoes
{
    public static void Collect(EntityManager em, World world, in PlayerActor player, PlayerSoulProfile profile, string spiritId, string item)
    {
        if (profile.PlatformId != player.PlatformId || !player.UserComponent.IsConnected || !Bridge.Exists(em, player.CharacterEntity)) return;
        var spirit = profile.Pool.Find(s => s.Id == spiritId);
        var vault = Vault.Instance;
        if (spirit == null || vault == null || spirit.Cargo == null) return;
        var before = spirit.Cargo;
        var reservations = new List<(string Name, int Amount)>();
        var keys = item == "all" ? new List<string>(before.Items?.Keys ?? new Dictionary<string, int>().Keys) : new List<string> { item };
        foreach (var name in keys)
        {
            if (reservations.Count >= Cargo.MaxKinds) break;
            if (!Cargo.Reserve(spirit.Cargo, name, out var next, out int amount)) continue;
            spirit.Cargo = next;
            reservations.Add((name, amount));
        }
        if (reservations.Count == 0) return;
        if (!vault.PersistCargo())
        {
            spirit.Cargo = before;
            vault.MarkDirty();
            Bridge.SendChat(em, player.UserComponent, Locale.Get("Çanta kaydedilemedi; eşya aktarımı yapılmadı."));
            return;
        }

        long delivered = 0;
        bool uncertain = false;
        foreach (var reservation in reservations)
        {
            try
            {
                int accepted = Freight.Deliver(em, world, player.CharacterEntity, reservation.Name, reservation.Amount);
                if (Cargo.Settle(spirit.Cargo, reservation.Name, accepted, out var next))
                {
                    spirit.Cargo = next;
                    delivered += accepted;
                }
                else uncertain = true;
            }
            catch { uncertain = true; }
        }
        bool saved = vault.PersistCargo();
        Expeditions.SyncProfileHud(em, profile, player.CharacterEntity);
        string message = uncertain || !saved
            ? Locale.Get("Bazı aktarımlar doğrulanamadı; bekleyen eşyalar yeniden verilmemek üzere çantada işaretlendi.")
            : string.Format(Locale.Culture, Locale.Get("{0} eşya alındı. Envantere sığmayanlar ruhun çantasında kaldı."), delivered);
        Bridge.SendChat(em, player.UserComponent, message);
    }

    public static List<HudBagItemView> BuildViews(World? world, SpiritRecord spirit)
    {
        var result = new List<HudBagItemView>();
        var state = spirit.Cargo;
        if (state?.Items != null)
            foreach (var pair in state.Items)
                if (pair.Value > 0) result.Add(BuildView(world, pair.Key, pair.Value, false));
        if (state?.Pending != null)
            foreach (var pair in state.Pending)
                if (pair.Value > 0) result.Add(BuildView(world, pair.Key, pair.Value, true));
        return result;
    }

    private static HudBagItemView BuildView(World? world, string name, int amount, bool pending)
    {
        var view = new HudBagItemView
        {
            IsCargo = true, IsCargoPending = pending, CargoPrefab = name, CargoAmount = amount,
            DisplayName = Nomenclature.HumanizeEquipmentName(name, Locale.Get("Görev ganimeti")),
            StatSummary = pending ? Locale.Get("Aktarım belirsiz; otomatik tekrar kapalı.") : Locale.Get("Bu eşya yalnızca seçili ruhun görev çantasında saklanır.")
        };
        if (world is not { IsCreated: true } || !Auras.TryFindItemGuidByName(world, name, out var guid)) return view;
        view.PrefabGuid = guid._Value;
        try
        {
            var data = Bridge.GetGameDataSystem(world);
            var managed = data?.ManagedDataRegistry.GetOrDefaultWithoutLogging<ManagedItemData>(guid);
            if (managed != null && !managed.WasCollected && Localization.Initialized && Localization.HasKey(managed.Name.Key))
            {
                string localized = Localization.Get(managed.Name, false);
                if (!string.IsNullOrWhiteSpace(localized)) view.DisplayName = localized;
            }
        }
        catch { }
        return view;
    }
}
