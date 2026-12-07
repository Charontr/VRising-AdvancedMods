using System;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Freight
{
    public static int Accepted(int requested, AddItemResult result, int remainder)
    {
        if (requested <= 0) return 0;
        bool success = result is AddItemResult.Success_Complete or AddItemResult.Success_Partial or AddItemResult.Success_Equipped;
        if (!success) return 0;
        if (remainder < 0 || remainder > requested || (result == AddItemResult.Success_Complete && remainder != 0))
            throw new InvalidOperationException("Invalid native item delivery remainder");
        return requested - remainder;
    }

    public static int Deliver(EntityManager em, World world, Entity player, string name, int amount)
    {
        if (amount <= 0 || !Bridge.Exists(em, player) || !Auras.TryFindItemGuidByName(world, name, out var guid)) return 0;
        var data = Bridge.GetGameDataSystem(world);
        if (data == null || !data.ItemHashLookupMap.IsCreated || !data.ItemHashLookupMap.ContainsKey(guid)) return 0;
        var settings = AddItemSettings.Create(em, data.ItemHashLookupMap, false, default, default, false, false, false, default);
        var response = InventoryUtilitiesServer.TryAddItem(settings, player, guid, amount);
        return Accepted(amount, response.Result, response.RemainingAmount);
    }
}
