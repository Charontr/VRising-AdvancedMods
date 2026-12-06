using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using BepInEx;

namespace AdvancedLoot.Engine;

public sealed class AlsCrossStateDoc
{
    public Dictionary<string, int> Players { get; set; } = new();
}

public sealed class AfCrossEntry
{
    public double CastleSpeedPct { get; set; }
    public double LootBonusPct { get; set; }
}

public sealed class AfCrossStateDoc
{
    public Dictionary<string, AfCrossEntry> Players { get; set; } = new();
}

public static class Nexus
{
    // CACHED_CROSS_STATE
    private static readonly ConcurrentDictionary<ulong, int> MasteryTotals = new();
    private static readonly ConcurrentDictionary<ulong, float> SpiritLootPct = new();
    private static DateTime _lastPollUtc = DateTime.MinValue;
    private static int _pollBusy;
    private static string? _crossDir;

    // LOOT_MODIFIERS
    public static void GetPlayerLootBoost(ulong platformId, out float rareChanceBonus, out float stackScale)
    {
        PollCrossStateIfNeeded();

        int mastery = 0;
        float spiritPct = 0f;

        if (platformId != 0)
        {
            MasteryTotals.TryGetValue(platformId, out mastery);
            SpiritLootPct.TryGetValue(platformId, out spiritPct);
        }
        else
        {
            foreach (var kv in MasteryTotals)
                if (kv.Value > mastery) mastery = kv.Value;
            foreach (var kv in SpiritLootPct)
                if (kv.Value > spiritPct) spiritPct = kv.Value;
        }

        float fromMasteryChance = MathF.Min(0.12f, mastery * 0.0008f);
        float fromSpiritChance = MathF.Min(0.10f, spiritPct * 0.01f);
        rareChanceBonus = MathF.Min(0.22f, fromMasteryChance + fromSpiritChance);

        float fromMasteryQty = MathF.Min(0.20f, mastery * 0.0012f);
        float fromSpiritQty = MathF.Min(0.15f, spiritPct * 0.012f);
        stackScale = 1.0f + MathF.Min(0.35f, fromMasteryQty + fromSpiritQty);
    }

    private static void PollCrossStateIfNeeded()
    {
        DateTime now = DateTime.UtcNow;
        if ((now - _lastPollUtc).TotalSeconds < 2.5)
            return;

        _lastPollUtc = now;
        if (Interlocked.CompareExchange(ref _pollBusy, 1, 0) != 0)
            return;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                string dir = EnsureCrossDir();
                string alsPath = Path.Combine(dir, "als_state.json");
                if (File.Exists(alsPath))
                {
                    using var fs = new FileStream(alsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var sr = new StreamReader(fs, Encoding.UTF8);
                    var doc = JsonSerializer.Deserialize<AlsCrossStateDoc>(sr.ReadToEnd());
                    if (doc?.Players != null)
                    {
                        foreach (var kv in doc.Players)
                            if (ulong.TryParse(kv.Key, out ulong pid))
                                MasteryTotals[pid] = Math.Max(0, kv.Value);
                    }
                }

                string afPath = Path.Combine(dir, "af_state.json");
                if (File.Exists(afPath))
                {
                    using var fs = new FileStream(afPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    using var sr = new StreamReader(fs, Encoding.UTF8);
                    var doc = JsonSerializer.Deserialize<AfCrossStateDoc>(sr.ReadToEnd());
                    if (doc?.Players != null)
                    {
                        foreach (var kv in doc.Players)
                            if (ulong.TryParse(kv.Key, out ulong pid) && kv.Value != null)
                                SpiritLootPct[pid] = Math.Clamp((float)kv.Value.LootBonusPct, 0f, 25f);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _pollBusy, 0);
            }
        }, null);
    }

    private static string EnsureCrossDir()
    {
        if (!string.IsNullOrEmpty(_crossDir))
            return _crossDir!;

        string root = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(Path.GetFileName(root), "VRising_Server", StringComparison.OrdinalIgnoreCase))
        {
            string? parent = Path.GetDirectoryName(root);
            if (!string.IsNullOrEmpty(parent))
                root = parent;
        }

        _crossDir = Path.Combine(root, "BepInEx", "AdvancedCrossData");
        Directory.CreateDirectory(_crossDir);
        return _crossDir;
    }

    public static void Reset()
    {
        MasteryTotals.Clear();
        SpiritLootPct.Clear();
        _lastPollUtc = DateTime.MinValue;
    }
}
