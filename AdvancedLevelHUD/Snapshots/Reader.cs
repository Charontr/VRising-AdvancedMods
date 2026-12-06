using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Vocabulary;
using UnityEngine;

namespace AdvancedLevelHUD.Snapshots;

// LIVE_BRANCH_SNAPSHOT
public sealed class SubskillState
{
    public int Level { get; set; }
    public double Value { get; set; }
}

public sealed class BranchState
{
    public BranchMeta Meta { get; }
    public int Level { get; set; }
    public double CurrentXp { get; set; }
    public double NextXp { get; set; } = 75.0;
    public int FocusedSlot { get; set; } = -1;
    public SubskillState[] Subskills { get; } = new SubskillState[5];

    public float FillRatio => NextXp > 0.001 ? Mathf.Clamp01((float)(CurrentXp / NextXp)) : 0f;
    public bool HasAnyProgress => Level > 0 || CurrentXp > 0.01;

    public BranchState(BranchMeta meta)
    {
        Meta = meta;
        for (int i = 0; i < 5; i++)
            Subskills[i] = new SubskillState();
    }

    public string BuildShortActiveSummary()
    {
        var parts = new List<string>(3);
        for (int i = 0; i < 5; i++)
        {
            if (Subskills[i].Value <= 0.0001)
                continue;

            var sm = Meta.Subskills[i];
            parts.Add($"{sm.Name}: {sm.FormatValue(Subskills[i].Value)}");
            if (parts.Count >= 2)
                break;
        }

        return parts.Count > 0 ? string.Join("  |  ", parts) : string.Empty;
    }
}

public static class Reader
{
    // JSON_DTOS
    private sealed class RawDb
    {
        public int SchemaVersion { get; set; } = 2;
        public Dictionary<string, RawPlayer>? Players { get; set; }
    }

    private sealed class RawPlayer
    {
        public int SchemaVersion { get; set; } = 3;
        public ulong PlatformId { get; set; }
        public string? CharacterName { get; set; }
        public Dictionary<string, RawBranch>? Branches { get; set; }
    }

    private sealed class RawBranch
    {
        public int Level { get; set; }
        public double CurrentXp { get; set; }
        public int FocusedSlot { get; set; } = -1;
        public List<RawSubskill>? Subskills { get; set; }
    }

    private sealed class RawSubskill
    {
        public int Level { get; set; }
        public double Value { get; set; }
        public double Percent { get; set; }
    }

    // STATE
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    private static readonly Dictionary<string, BranchState> StatesByKey = CreateInitialMap();
    private static readonly Dictionary<string, (int Level, double Xp)> PreviousProgress = new(StringComparer.OrdinalIgnoreCase);

    public static string PlayerName { get; private set; } = Captions.DefaultVampireName;
    public static int TotalLevel { get; private set; }
    public static int ActiveBranchCount { get; private set; }
    public static string? MostRecentBranchKey { get; private set; }
    public static int DataVersion { get; private set; } = 1;

    private static DateTime _lastWriteUtc = DateTime.MinValue;
    private static float _nextCheckTime;
    private static ulong _lastLocalPlatformId;
    private static bool _hasInitialBaseline;
    private static int _pollBusy;
    private static RawPlayer? _pendingPlayer;

    private static Dictionary<string, BranchState> CreateInitialMap()
    {
        var map = new Dictionary<string, BranchState>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < Taxonomy.All.Count; i++)
        {
            var meta = Taxonomy.All[i];
            map[meta.Key] = new BranchState(meta);
        }
        return map;
    }

    public static BranchState GetState(string key)
    {
        if (string.Equals(key, "Axe", StringComparison.OrdinalIgnoreCase))
            key = "Axes";

        return StatesByKey.TryGetValue(key, out var st) ? st : StatesByKey["Lumberjack"];
    }

    public static void SetOptimisticFocus(string key, int slotIndex)
    {
        var st = GetState(key);
        st.FocusedSlot = slotIndex >= 0 && slotIndex < 5 ? slotIndex : -1;
        DataVersion++;
    }

    public static void RequestImmediateRefresh()
    {
        _lastWriteUtc = DateTime.MinValue;
        _nextCheckTime = Time.unscaledTime + 0.12f;
    }

    // POLLING
    public static void PollIfNeeded(ulong localPlatformId, string fallbackCharName)
    {
        if (!string.IsNullOrWhiteSpace(fallbackCharName) && PlayerName == Captions.DefaultVampireName)
            PlayerName = fallbackCharName;

        var ready = Interlocked.Exchange(ref _pendingPlayer, null);
        if (ready != null)
            ApplyPlayerSnapshot(ready, fallbackCharName);

        if (Time.unscaledTime < _nextCheckTime && localPlatformId == _lastLocalPlatformId)
            return;

        _nextCheckTime = Time.unscaledTime + 0.50f;
        bool platformChanged = localPlatformId != _lastLocalPlatformId && localPlatformId != 0;
        if (platformChanged)
            _lastLocalPlatformId = localPlatformId;

        if (Interlocked.CompareExchange(ref _pollBusy, 1, 0) != 0)
            return;

        string path = Path.Combine(Layout.DataDirectory, "players.json");
        ulong targetPid = localPlatformId;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                if (!File.Exists(path))
                    return;

                DateTime writeUtc = File.GetLastWriteTimeUtc(path);
                if (!platformChanged && writeUtc == _lastWriteUtc)
                    return;

                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs, Encoding.UTF8);
                string json = sr.ReadToEnd();
                if (string.IsNullOrWhiteSpace(json))
                    return;

                var db = JsonSerializer.Deserialize<RawDb>(json, JsonOpts);
                if (db?.Players == null || db.Players.Count == 0)
                    return;

                RawPlayer? chosen = null;
                if (targetPid != 0 && db.Players.TryGetValue(targetPid.ToString(), out var exact))
                {
                    chosen = exact;
                }
                else
                {
                    foreach (var kvp in db.Players)
                    {
                        chosen = kvp.Value;
                        if (targetPid != 0 && kvp.Value.PlatformId == targetPid)
                            break;
                    }
                }

                if (chosen == null)
                    return;

                chosen.SchemaVersion = db.SchemaVersion > 0 ? db.SchemaVersion : 2;
                _lastWriteUtc = writeUtc;
                Interlocked.Exchange(ref _pendingPlayer, chosen);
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

    private static void ApplyPlayerSnapshot(RawPlayer raw, string fallbackCharName)
    {
        if (!string.IsNullOrWhiteSpace(raw.CharacterName))
            PlayerName = raw.CharacterName!;
        else if (!string.IsNullOrWhiteSpace(fallbackCharName))
            PlayerName = fallbackCharName;

        int totalLvl = 0;
        int activeCnt = 0;
        string? bestDeltaKey = null;
        double bestDeltaScore = 0.0;

        for (int i = 0; i < Taxonomy.All.Count; i++)
        {
            var meta = Taxonomy.All[i];
            var st = StatesByKey[meta.Key];

            int newLvl = 0;
            double newXp = 0.0;

            if (raw.Branches != null && raw.Branches.TryGetValue(meta.Key, out var rb) && rb != null)
            {
                newLvl = Math.Max(0, rb.Level);
                newXp = Math.Max(0.0, rb.CurrentXp);
                st.FocusedSlot = rb.FocusedSlot is >= 0 and < 5 ? rb.FocusedSlot : -1;

                for (int s = 0; s < 5; s++)
                {
                    int skLvl = 0;
                    double skVal = 0.0;
                    if (rb.Subskills != null && s < rb.Subskills.Count && rb.Subskills[s] != null)
                    {
                        skLvl = Math.Max(0, rb.Subskills[s].Level);
                        skVal = rb.Subskills[s].Value;
                        if (skVal <= 0.0 && (skLvl > 0 || rb.Subskills[s].Percent > 0.0))
                        {
                            var sm = meta.Subskills[s];
                            double mid = skLvl > 0 ? skLvl * ((sm.StepMin + sm.StepMax) * 0.5) : rb.Subskills[s].Percent;
                            skVal = Math.Clamp(Math.Round(mid, 2, MidpointRounding.AwayFromZero), 0.0, sm.MaxCap);
                        }
                    }

                    st.Subskills[s].Level = skLvl;
                    st.Subskills[s].Value = skVal;
                }

                if (raw.SchemaVersion < 3 && meta.Key is "Lumberjack" or "Miner" or "Gardener")
                    MigrateLegacyGatherPreview(st);

                if (raw.SchemaVersion < 5)
                    MigrateLegacyV4Preview(st);
            }
            else
            {
                st.FocusedSlot = -1;
                for (int s = 0; s < 5; s++)
                {
                    st.Subskills[s].Level = 0;
                    st.Subskills[s].Value = 0.0;
                }
            }

            if (_hasInitialBaseline && PreviousProgress.TryGetValue(meta.Key, out var prev))
            {
                double delta = (newLvl - prev.Level) * 1000.0 + (newXp - prev.Xp);
                if (delta > bestDeltaScore + 0.001)
                {
                    bestDeltaScore = delta;
                    bestDeltaKey = meta.Key;
                }
            }

            PreviousProgress[meta.Key] = (newLvl, newXp);
            st.Level = newLvl;
            st.CurrentXp = newXp;
            st.NextXp = Taxonomy.GetRequiredXpForNextLevel(newLvl);

            totalLvl += newLvl;
            if (st.HasAnyProgress)
                activeCnt++;
        }

        if (!_hasInitialBaseline)
        {
            _hasInitialBaseline = true;
            double highestScore = 0.0;
            for (int i = 0; i < Taxonomy.All.Count; i++)
            {
                var st = StatesByKey[Taxonomy.All[i].Key];
                double sc = st.Level * 1000.0 + st.CurrentXp;
                if (sc > highestScore)
                {
                    highestScore = sc;
                    MostRecentBranchKey = st.Meta.Key;
                }
            }
        }
        else if (bestDeltaKey != null)
        {
            MostRecentBranchKey = bestDeltaKey;
        }

        TotalLevel = totalLvl;
        ActiveBranchCount = activeCnt;
        DataVersion++;
    }

    private static void MigrateLegacyGatherPreview(BranchState st)
    {
        int old0Lvl = st.Subskills[0].Level;
        int old2Lvl = st.Subskills[2].Level;
        double old2Val = st.Subskills[2].Value;

        int areaLvl = Math.Min(14, old0Lvl);
        int carryLvl = Math.Max(0, old0Lvl - areaLvl);

        st.Subskills[0].Level = old2Lvl + carryLvl;
        st.Subskills[0].Value = Math.Min(100.0, Math.Round(old2Val + carryLvl * 0.45, 2));
        st.Subskills[2].Level = areaLvl;
        st.Subskills[2].Value = Math.Min(7.0, Math.Round(areaLvl * 0.5, 2));
    }

    private static void MigrateLegacyV4Preview(BranchState st)
    {
        if (st.Meta.Group == BranchGroup.Gather && st.Subskills[0].Value > 0.0)
        {
            var sm = st.Meta.Subskills[0];
            double newAvg = (sm.StepMin + sm.StepMax) * 0.5;
            st.Subskills[0].Value = Math.Clamp(Math.Round(st.Subskills[0].Value * (newAvg / 0.3), 1, MidpointRounding.AwayFromZero), sm.StepMin, sm.MaxCap);
        }

        if (st.Meta.Group == BranchGroup.Craft && st.Subskills[3].Value > 0.0)
        {
            var sm = st.Meta.Subskills[3];
            double newAvg = (sm.StepMin + sm.StepMax) * 0.5;
            st.Subskills[3].Value = Math.Clamp(Math.Round(st.Subskills[3].Value * (newAvg / 0.3), 1, MidpointRounding.AwayFromZero), sm.StepMin, sm.MaxCap);
        }

        for (int s = 0; s < 5; s++)
        {
            if (st.Subskills[s].Value > st.Meta.Subskills[s].MaxCap)
                st.Subskills[s].Value = st.Meta.Subskills[s].MaxCap;
        }
    }

    public static void Reset()
    {
        _lastWriteUtc = DateTime.MinValue;
        _hasInitialBaseline = false;
        PreviousProgress.Clear();
    }
}
