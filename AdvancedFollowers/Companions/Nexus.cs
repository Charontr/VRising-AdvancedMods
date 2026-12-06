using System;
using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using AdvancedFollowers.Interceptors;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Nexus
{
    // ASYNC_CROSS_MOD_STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly ConcurrentQueue<CrossBossFollowerEvent> PendingBossEvents = new();
    private static double _lastEventPollTime;
    private static DateTime _lastStateWriteUtc = DateTime.MinValue;
    private static int _eventScanBusy;
    private static int _stateWriteBusy;
    private static string? _crossDir;

    // ZERO_IO_MAIN_THREAD_EVENT_DRAIN
    public static void TickCrossModEvents(EntityManager em, World world)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return;

        int drained = 0;
        while (drained < 8 && PendingBossEvents.TryDequeue(out var ev))
        {
            drained++;
            if (ev.PlatformId == 0)
                continue;

            ApplyBossFollowerEvent(em, world, vault, ev);
        }

        double now = Bridge.GetServerTime(world);
        if (now - _lastEventPollTime < 2.0)
            return;

        _lastEventPollTime = now;
        if (Interlocked.CompareExchange(ref _eventScanBusy, 1, 0) != 0)
            return;

        string dir = EnsureCrossDir();
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                string eventsDir = Path.Combine(dir, "events");
                if (!Directory.Exists(eventsDir))
                    return;

                string[] files = Directory.GetFiles(eventsDir, "af_*.json");
                for (int i = 0; i < files.Length && i < 8; i++)
                {
                    try
                    {
                        string raw = File.ReadAllText(files[i], Utf8NoBom);
                        File.Delete(files[i]);
                        var parsed = JsonSerializer.Deserialize<CrossBossFollowerEvent>(raw);
                        if (parsed is { PlatformId: > 0 })
                            PendingBossEvents.Enqueue(parsed);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _eventScanBusy, 0);
            }
        }, null);
    }

    private static void ApplyBossFollowerEvent(EntityManager em, World world, Vault vault, CrossBossFollowerEvent ev)
    {
        var profile = vault.GetOrCreateProfile(ev.PlatformId, ev.CharacterName);
        Vault.NormalizeSlots(profile);
        profile.AncientShards = Math.Min(99, profile.AncientShards + Math.Max(0, ev.AncientShards));
        vault.MarkDirty();

        bool isOnline = Expeditions.TryResolveConnectedPlayer(em, world, ev.PlatformId, out var player);
        int targetSlot = profile.ActiveSlotIndex >= 0 && profile.ActiveSlotIndex < profile.Pool.Count
            ? profile.ActiveSlotIndex
            : (profile.SelectedSlotIndex >= 0 && profile.SelectedSlotIndex < profile.Pool.Count ? profile.SelectedSlotIndex : -1);

        if (targetSlot >= 0 && ev.SpiritXp > 0.5)
        {
            var targetSpirit = profile.Pool[targetSlot];
            if (isOnline)
            {
                Summoner.TryGetActiveSession(ev.PlatformId, out var sess);
                Captures.GrantSpiritXpAndLevelUp(em, in player, profile, targetSpirit, sess, ev.SpiritXp);
            }
            else
            {
                Formulas.AdvanceSpiritLevelsOffline(targetSpirit, ev.SpiritXp);
            }
        }

        if (isOnline)
        {
            Expeditions.SyncProfileHud(em, profile, player.CharacterEntity);
            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(Phrases.Turkish, Phrases.MsgCrossBossReward, Math.Round(ev.SpiritXp), ev.AncientShards, profile.AncientShards, Duties.ShardsRequiredForEvolution));
        }
        else
        {
            Expeditions.SyncProfileHud(em, profile, Entity.Null);
        }
    }

    // CROSS_STATE_PUBLISHER
    public static void SyncFollowerCrossState(Vault vault, bool forceImmediate)
    {
        DateTime now = DateTime.UtcNow;
        if (!forceImmediate && (now - _lastStateWriteUtc).TotalSeconds < 3.0)
            return;

        if (Interlocked.CompareExchange(ref _stateWriteBusy, 1, 0) != 0)
            return;

        _lastStateWriteUtc = now;
        var doc = new CrossFollowerStateDocument();
        foreach (var profile in vault.AllProfiles)
        {
            if (profile.PlatformId == 0)
                continue;

            double castlePct = 0.0;
            double lootPct = 0.0;

            for (int i = 0; i < profile.Pool.Count; i++)
            {
                var sp = profile.Pool[i];
                bool isActive = i == profile.ActiveSlotIndex;

                if (!isActive && sp.Duty == SpiritDutyKind.CastleWork)
                    castlePct += Duties.ComputeSpiritCastleSpeedPct(sp);
                else if (!isActive && sp.Duty == SpiritDutyKind.EssenceExpedition)
                    lootPct += 3.0 + Math.Min(4.0, sp.Level * 0.06);

                if (isActive)
                {
                    for (int b = 0; b < sp.BlessingIds.Count; b++)
                    {
                        if (sp.BlessingIds[b] == (int)BlessingKind.TreasureSense)
                            lootPct += 5.0 + sp.PrestigeStars * 1.5;
                    }
                }
            }

            doc.Players[profile.PlatformId.ToString()] = new CrossFollowerPlayerState
            {
                CastleSpeedPct = Math.Round(Math.Min(45.0, castlePct), 1),
                LootBonusPct = Math.Round(Math.Min(25.0, lootPct), 1)
            };
        }

        string dir = EnsureCrossDir();
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                string json = JsonSerializer.Serialize(doc);
                string dst = Path.Combine(dir, "af_state.json");
                string tmp = dst + ".tmp";
                File.WriteAllText(tmp, json, Utf8NoBom);
                File.Move(tmp, dst, true);
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _stateWriteBusy, 0);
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
        return _crossDir;
    }
}
