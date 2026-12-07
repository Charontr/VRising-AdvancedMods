using System;
using System.Collections.Generic;

namespace AdvancedFollowers.Roster;

public sealed class CargoState
{
    public Dictionary<string, int> Items { get; set; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> Pending { get; set; } = new(StringComparer.Ordinal);
}

public static class Cargo
{
    public const int MaxKinds = 32;
    public const int MaxTransfer = 10000;

    public static bool CanSummon(SpiritRecord spirit) => spirit.Duty == SpiritDutyKind.None;

    public static bool BlocksRemoval(SpiritRecord spirit)
        => spirit.Duty != SpiritDutyKind.None || spirit.PendingDutyBags > 0 || HasContents(spirit.Cargo);

    public static bool HasContents(CargoState? state)
    {
        if (state?.Items != null)
            foreach (var pair in state.Items) if (pair.Value > 0) return true;
        if (state?.Pending != null)
            foreach (var pair in state.Pending) if (pair.Value > 0) return true;
        return false;
    }

    private static CargoState Copy(CargoState? state) => new()
    {
        Items = state?.Items != null ? new(state.Items, StringComparer.Ordinal) : new(StringComparer.Ordinal),
        Pending = state?.Pending != null ? new(state.Pending, StringComparer.Ordinal) : new(StringComparer.Ordinal)
    };

    private static bool Valid(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160 || !name.StartsWith("Item_", StringComparison.Ordinal)) return false;
        foreach (char c in name) if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')) return false;
        return true;
    }

    public static bool TryStore(CargoState? state, string first, int firstAmount, string second, int secondAmount, out CargoState next)
    {
        next = state ?? new();
        if (!Valid(first) || !Valid(second) || firstAmount <= 0 || secondAmount <= 0) return false;
        var copy = Copy(state);
        var kinds = new HashSet<string>(copy.Items.Keys, StringComparer.Ordinal);
        kinds.UnionWith(copy.Pending.Keys); kinds.Add(first); kinds.Add(second);
        if (kinds.Count > MaxKinds || !Add(copy.Items, first, firstAmount) || !Add(copy.Items, second, secondAmount)) return false;
        next = copy;
        return true;
    }

    private static bool Add(Dictionary<string, int> items, string name, int amount)
    {
        long total = (items.TryGetValue(name, out int previous) ? previous : 0L) + amount;
        if (total < 0 || total > int.MaxValue) return false;
        if (total > 0) items[name] = (int)total;
        return true;
    }

    public static bool Reserve(CargoState? state, string name, out CargoState next, out int amount)
    {
        next = state ?? new(); amount = 0;
        if (!Valid(name) || state?.Items == null || !state.Items.TryGetValue(name, out int available) || available <= 0 ||
            (state.Pending != null && state.Pending.TryGetValue(name, out int pending) && pending > 0)) return false;
        amount = Math.Min(MaxTransfer, available);
        var copy = Copy(state);
        if (available == amount) copy.Items.Remove(name); else copy.Items[name] = available - amount;
        copy.Pending[name] = amount;
        next = copy;
        return true;
    }

    public static bool Settle(CargoState state, string name, int accepted, out CargoState next)
    {
        next = state;
        if (state.Pending == null || !state.Pending.TryGetValue(name, out int reserved) || reserved <= 0 ||
            accepted < 0 || accepted > reserved) return false;
        var copy = Copy(state);
        if (!Add(copy.Items, name, reserved - accepted)) return false;
        copy.Pending.Remove(name);
        next = copy;
        return true;
    }
}
