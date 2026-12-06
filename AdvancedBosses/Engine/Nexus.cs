using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using BepInEx;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public sealed class CrossBossLevelReward
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int BossKind { get; set; }
    public int BossLevel { get; set; }
    public int NemesisRank { get; set; }
    public double MasteryXp { get; set; }
}

public sealed class CrossBossFollowerReward
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int BossKind { get; set; }
    public int BossLevel { get; set; }
    public int NemesisRank { get; set; }
    public double SpiritXp { get; set; }
    public int AncientShards { get; set; }
}

public static class Nexus
{
    // STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static EntityQuery _playerQuery;
    private static World? _queryWorld;
    private static bool _queryReady;
    private static long _eventSeq;
    private static string? _eventsDir;

    // BOSS_REWARD_DISPATCH
    public static void PublishBossDefeatRewards(
        EntityManager em,
        World world,
        float3 deathPos,
        int bossLevel,
        int bossKind,
        int nemesisRank)
    {
        EnsureQuery(em, world);
        if (_playerQuery.IsEmptyIgnoreFilter)
            return;

        double masteryXp = bossKind switch
        {
            2 => 55.0 + bossLevel * 1.8 + nemesisRank * 22.0,
            3 => 25.0 + bossLevel * 1.1,
            _ => 35.0 + bossLevel * 1.4
        };

        double spiritXp = bossKind switch
        {
            2 => 95.0 + bossLevel * 2.8 + nemesisRank * 35.0,
            3 => 45.0 + bossLevel * 1.6,
            _ => 65.0 + bossLevel * 2.2
        };

        int shards = bossKind switch
        {
            2 => Math.Clamp(1 + nemesisRank / 2, 1, 3),
            3 => 1,
            _ => bossLevel >= 55 ? 2 : 1
        };

        string eventsDir = EnsureEventsDir();
        var players = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity p = players[i];
                if (!Bridge.TryRead<PlayerCharacter>(em, p, out var pc) || pc.UserEntity == Entity.Null)
                    continue;

                if (!Bridge.TryRead<User>(em, pc.UserEntity, out var usr) || !usr.IsConnected)
                    continue;

                if (!Bridge.TryReadPosition(em, p, out float3 pPos) || math.distancesq(pPos.xz, deathPos.xz) > 65f * 65f)
                    continue;

                string charName = pc.Name.ToString();
                if (string.IsNullOrWhiteSpace(charName))
                    charName = usr.CharacterName.ToString();
                ulong pid = usr.PlatformId != 0 ? usr.PlatformId : (ulong)Math.Abs(charName.GetHashCode()) + 1000UL;

                var alsPayload = new CrossBossLevelReward
                {
                    PlatformId = pid,
                    CharacterName = charName,
                    BossKind = bossKind,
                    BossLevel = bossLevel,
                    NemesisRank = nemesisRank,
                    MasteryXp = Math.Round(masteryXp, 1)
                };

                var afPayload = new CrossBossFollowerReward
                {
                    PlatformId = pid,
                    CharacterName = charName,
                    BossKind = bossKind,
                    BossLevel = bossLevel,
                    NemesisRank = nemesisRank,
                    SpiritXp = Math.Round(spiritXp, 1),
                    AncientShards = shards
                };

                long seq = Interlocked.Increment(ref _eventSeq);
                long stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                QueueEventWrite(eventsDir, $"als_{stamp}_{seq}_{pid}.json", JsonSerializer.Serialize(alsPayload));
                QueueEventWrite(eventsDir, $"af_{stamp}_{seq}_{pid}.json", JsonSerializer.Serialize(afPayload));
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }
    }

    private static void QueueEventWrite(string dir, string fileName, string content)
    {
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                string dst = Path.Combine(dir, fileName);
                string tmp = dst + ".tmp";
                File.WriteAllText(tmp, content, Utf8NoBom);
                File.Move(tmp, dst, true);
            }
            catch
            {
            }
        }, null);
    }

    private static string EnsureEventsDir()
    {
        if (!string.IsNullOrEmpty(_eventsDir))
            return _eventsDir!;

        string root = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(Path.GetFileName(root), "VRising_Server", StringComparison.OrdinalIgnoreCase))
        {
            string? parent = Path.GetDirectoryName(root);
            if (!string.IsNullOrEmpty(parent))
                root = parent;
        }

        _eventsDir = Path.Combine(root, "BepInEx", "AdvancedCrossData", "events");
        Directory.CreateDirectory(_eventsDir);
        return _eventsDir;
    }

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        if (_queryReady && _queryWorld != null && _queryWorld != world)
        {
            try { _playerQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        if (_queryReady)
        {
            try { _playerQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _queryWorld = null;
    }
}
