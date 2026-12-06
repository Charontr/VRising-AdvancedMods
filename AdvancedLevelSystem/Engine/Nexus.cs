using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using BepInEx;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public sealed class CrossBossLevelEvent
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int BossKind { get; set; }
    public int BossLevel { get; set; }
    public int NemesisRank { get; set; }
    public double MasteryXp { get; set; }
}

public sealed class CrossFollowerEntry
{
    public double CastleSpeedPct { get; set; }
    public double LootBonusPct { get; set; }
}

public sealed class CrossFollowerStateDoc
{
    public Dictionary<string, CrossFollowerEntry> Players { get; set; } = new();
}

public sealed class CrossLevelStateDoc
{
    public Dictionary<string, int> Players { get; set; } = new();
}

public static class Nexus
{
    // STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly ConcurrentDictionary<ulong, double> SpiritCastleSpeeds = new();
    private static readonly ConcurrentQueue<CrossBossLevelEvent> PendingBossEvents = new();
    private static EntityQuery _playerQuery;
    private static World? _queryWorld;
    private static bool _queryReady;
    private static double _lastEventTickTime;
    private static double _lastStateSyncTime;
    private static int _ioBusy;
    private static string? _crossDir;

    // CASTLE_STATION_BONUS_QUERY
    public static double GetSpiritCastleSpeedPct(ulong platformId)
    {
        return platformId != 0 && SpiritCastleSpeeds.TryGetValue(platformId, out double v) ? v : 0.0;
    }

    // SERVER_TICK
    public static void Tick(EntityManager em, World world)
    {
        ApplyQueuedBossRewards(em, world);

        double now = Runtime.GetServerTime(world);
        if (now - _lastEventTickTime < 1.6)
            return;

        _lastEventTickTime = now;
        bool syncStateToo = now - _lastStateSyncTime >= 3.2;
        if (Interlocked.CompareExchange(ref _ioBusy, 1, 0) != 0)
            return;

        Dictionary<string, int>? totals = null;
        if (syncStateToo)
        {
            _lastStateSyncTime = now;
            totals = Store.Instance.BuildCrossMasteryTotals();
        }

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                ScanPendingEventFiles();
                if (totals != null)
                    SyncCrossStateFiles(totals);
            }
            finally
            {
                Interlocked.Exchange(ref _ioBusy, 0);
            }
        }, null);
    }

    private static void ScanPendingEventFiles()
    {
        try
        {
            string eventsDir = Path.Combine(EnsureCrossDir(), "events");
            if (!Directory.Exists(eventsDir))
                return;

            string[] files = Directory.GetFiles(eventsDir, "als_*.json");
            for (int i = 0; i < files.Length && i < 8; i++)
            {
                try
                {
                    string raw = File.ReadAllText(files[i], Utf8NoBom);
                    File.Delete(files[i]);
                    var ev = JsonSerializer.Deserialize<CrossBossLevelEvent>(raw);
                    if (ev != null && ev.PlatformId != 0 && ev.MasteryXp > 0.5)
                        PendingBossEvents.Enqueue(ev);
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
    }

    private static void ApplyQueuedBossRewards(EntityManager em, World world)
    {
        if (PendingBossEvents.IsEmpty)
            return;

        EnsureQuery(em, world);
        int processed = 0;
        while (processed < 8 && PendingBossEvents.TryDequeue(out var ev))
        {
            processed++;
            if (!TryFindOnlinePlayer(em, world, ev.PlatformId, out var player))
                continue;

            var weaponBranch = player.EquippedWeaponBranch is not null and not BranchId.Fishing
                ? player.EquippedWeaponBranch.Value
                : BranchId.Sword;
            var spellBranch = Store.Instance.GetHighestSpellBranch(player.PlatformId);

            string tag = ev.BossKind == 2 ? Texts.CrossTagNemesis : (ev.BossKind == 3 ? Texts.CrossTagMiniBoss : Texts.CrossTagBossSynergy);
            var wOut = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, weaponBranch, ev.MasteryXp * 0.55);
            Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, wOut, true, tag);

            var sOut = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, spellBranch, ev.MasteryXp * 0.45);
            Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, sOut, true, tag);
        }
    }

    private static bool TryFindOnlinePlayer(EntityManager em, World world, ulong platformId, out ResolvedPlayer resolved)
    {
        resolved = default;
        if (_playerQuery.IsEmptyIgnoreFilter)
            return false;

        var chars = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < chars.Length; i++)
            {
                if (Resolver.TryBuildResolvedPlayer(em, world, chars[i], out var candidate) &&
                    candidate.PlatformId == platformId &&
                    candidate.UserData.IsConnected)
                {
                    resolved = candidate;
                    return true;
                }
            }
        }
        finally
        {
            if (chars.IsCreated)
                chars.Dispose();
        }

        return false;
    }

    private static void SyncCrossStateFiles(Dictionary<string, int> masteryTotals)
    {
        try
        {
            string dir = EnsureCrossDir();
            string alsJson = JsonSerializer.Serialize(new CrossLevelStateDoc { Players = masteryTotals });
            string alsDst = Path.Combine(dir, "als_state.json");
            string alsTmp = alsDst + ".tmp";
            File.WriteAllText(alsTmp, alsJson, Utf8NoBom);
            File.Move(alsTmp, alsDst, true);

            string afPath = Path.Combine(dir, "af_state.json");
            if (File.Exists(afPath))
            {
                using var fs = new FileStream(afPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs, Utf8NoBom);
                var afDoc = JsonSerializer.Deserialize<CrossFollowerStateDoc>(sr.ReadToEnd());
                if (afDoc?.Players != null)
                {
                    SpiritCastleSpeeds.Clear();
                    foreach (var kv in afDoc.Players)
                        if (ulong.TryParse(kv.Key, out ulong pid) && kv.Value != null)
                            SpiritCastleSpeeds[pid] = Math.Clamp(kv.Value.CastleSpeedPct, 0.0, 45.0);
                }
            }
        }
        catch
        {
        }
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

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        _playerQuery = Runtime.CreateQuery<PlayerCharacter>(em, true);
        _queryWorld = world;
        _queryReady = true;
    }
}
