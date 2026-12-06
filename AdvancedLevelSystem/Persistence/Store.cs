using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;

namespace AdvancedLevelSystem.Persistence;

public sealed partial class Store : IDisposable
{
    // SINGLETON
    public static Store Instance { get; private set; } = null!;

    // CONSTANTS
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // STATE
    private readonly ManualLogSource _log;
    private readonly string _mainFilePath;
    private readonly string _tempFilePath;
    private readonly string _backupFilePath;
    private readonly object _sync = new();
    private readonly object _diskLock = new();
    private readonly Random _rng = new();
    private readonly Timer _flushTimer;
    private PlayerDatabase _db = new();
    private DateTime _lastSaveUtc;
    private int _bgFlushQueued;
    private bool _dirty;
    private bool _disposed;

    public int PlayerCount
    {
        get
        {
            lock (_sync)
            {
                return _db.Players.Count;
            }
        }
    }

    // LIFECYCLE
    public Store(ManualLogSource log, Options options)
    {
        _log = log;
        Directory.CreateDirectory(options.DataDirectory);
        _mainFilePath = Path.Combine(options.DataDirectory, "players.json");
        _tempFilePath = Path.Combine(options.DataDirectory, "players.json.tmp");
        _backupFilePath = Path.Combine(options.DataDirectory, "players.json.bak");

        LoadFromDisk();
        if (_dirty)
            FlushToDisk();
        Instance = this;

        _flushTimer = new Timer(OnTimerTick, null, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(4));
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
    }

    // QUERIES_AND_MUTATIONS
    public double GetSkillValue(ulong platformId, string characterName, BranchId branch, SkillSlot slot)
    {
        if (platformId == 0)
            return 0.0;

        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            return player.GetOrCreateBranch(branch).GetValue(branch, slot);
        }
    }

    public (int Level, double Value) GetSkillLevelAndValue(ulong platformId, string characterName, BranchId branch, SkillSlot slot)
    {
        if (platformId == 0)
            return (0, 0.0);

        lock (_sync)
        {
            var rec = GetOrCreatePlayerUnsafe(platformId, characterName).GetOrCreateBranch(branch);
            int idx = (int)slot;
            return (rec.Subskills[idx].Level, rec.GetValue(branch, slot));
        }
    }

    public (double First, double Second, double Third, double Fourth, double Fifth) GetBranchSkills(
        ulong platformId,
        string characterName,
        BranchId branch)
    {
        if (platformId == 0)
            return (0, 0, 0, 0, 0);

        lock (_sync)
        {
            var rec = GetOrCreatePlayerUnsafe(platformId, characterName).GetOrCreateBranch(branch);
            return (
                rec.GetValue(branch, SkillSlot.First),
                rec.GetValue(branch, SkillSlot.Second),
                rec.GetValue(branch, SkillSlot.Third),
                rec.GetValue(branch, SkillSlot.Fourth),
                rec.GetValue(branch, SkillSlot.Fifth)
            );
        }
    }

    public (int Level, double CurrentXp, int RequiredXp, (int Level, double Value)[] Skills) GetBranchSnapshot(
        ulong platformId,
        string characterName,
        BranchId branch)
    {
        lock (_sync)
        {
            var rec = GetOrCreatePlayerUnsafe(platformId, characterName).GetOrCreateBranch(branch);
            var arr = new (int Level, double Value)[Branches.SubskillCount];
            for (int i = 0; i < Branches.SubskillCount; i++)
                arr[i] = (rec.Subskills[i].Level, rec.GetValue(branch, (SkillSlot)i));

            int req = Progression.CalculateRequiredXp(rec.Level, Options.Instance.BaseLevelXp.Value);
            return (rec.Level, rec.CurrentXp, req, arr);
        }
    }

    public List<(BranchId Branch, int Level, double CurrentXp, int RequiredXp)> GetActiveBranchesSnapshot(
        ulong platformId,
        string characterName)
    {
        var list = new List<(BranchId, int, double, int)>();
        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            int baseXp = Options.Instance.BaseLevelXp.Value;
            for (int i = 0; i < Branches.All.Length; i++)
            {
                var b = Branches.All[i];
                if (!player.Branches.TryGetValue(b.ToString(), out var rec) || rec == null)
                    continue;

                rec.EnsureSlots(b);
                if (rec.Level > 0 || rec.CurrentXp > 0.01)
                    list.Add((b, rec.Level, rec.CurrentXp, Progression.CalculateRequiredXp(rec.Level, baseXp)));
            }
        }

        return list;
    }

    public XpAwardOutcome GrantBranchXp(
        ulong platformId,
        string characterName,
        BranchId branch,
        double rawBaseXp,
        int actionCount = 1)
    {
        XpAwardOutcome outcome;
        bool leveledUp;

        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            outcome = Progression.AwardXp(
                player,
                branch,
                rawBaseXp,
                Options.Instance.BaseLevelXp.Value,
                Options.Instance.GlobalXpMultiplier.Value,
                _rng,
                actionCount);

            _dirty = true;
            leveledUp = outcome.LevelUps.Count > 0;
        }

        if (leveledUp)
            QueueBackgroundFlush();

        return outcome;
    }

    public void QueueBackgroundFlush()
    {
        if (_disposed || Interlocked.CompareExchange(ref _bgFlushQueued, 1, 0) != 0)
            return;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                FlushToDisk();
            }
            finally
            {
                Interlocked.Exchange(ref _bgFlushQueued, 0);
            }
        }, null);
    }

    public int NextInt(int minInclusive, int maxExclusive) { lock (_sync) return _rng.Next(minInclusive, maxExclusive); }
    public bool RollTrigger(double score) { lock (_sync) return Progression.RollTriggerScore(score, _rng); }
    public int ComputeFlatBonus(double flatValue) { lock (_sync) return Progression.ComputeFlatBonusCount(flatValue, _rng); }
    public double RollGatherXp(in GatherNodeProfile nodeProfile, out string bonusTag) { lock (_sync) return Progression.RollGatherNodeXp(in nodeProfile, _rng, out bonusTag); }
    public double RollCraftXp(in CraftRecipeProfile recipeProfile, out string bonusTag) { lock (_sync) return Progression.RollStationCraftXp(in recipeProfile, _rng, out bonusTag); }
    public double RollConstructionXp(string blueprintName, int totalCost, bool isRepair, out string bonusTag) { lock (_sync) return Progression.RollConstructionXp(blueprintName, totalCost, isRepair, _rng, out bonusTag); }
    public double RollFishingXp(string itemName) { lock (_sync) return Progression.RollFishingCatchXp(itemName, _rng); }

    public double RollCombatXp(in CombatKillProfile killProfile, out string bonusTag)
    {
        lock (_sync)
        {
            return Progression.RollCombatKillXp(
                in killProfile,
                Options.Instance.VBloodBonusMultiplier.Value,
                Options.Instance.SkullMobBonusMultiplier.Value,
                Options.Instance.EliteMobBonusMultiplier.Value,
                _rng,
                out bonusTag);
        }
    }

    // DISK_IO
    public void FlushToDisk()
    {
        lock (_diskLock)
        {
            string? payload = null;
            string nowLocal = DateTime.Now.ToString("dd MMMM yyyy HH:mm:ss", Texts.TurkishCulture);
            lock (_sync)
            {
                if (!_dirty)
                    return;

                _db.SchemaVersion = 5;
                _db.UpdatedAtUtc = DateTime.UtcNow.ToString("O");
                foreach (var kv in _db.Players)
                {
                    if (kv.Value != null)
                        kv.Value.UpdatedAtLocal = nowLocal;
                }

                payload = JsonSerializer.Serialize(_db, JsonOptions);
                _dirty = false;
                _lastSaveUtc = DateTime.UtcNow;
            }

            if (payload == null)
                return;

            try
            {
                File.WriteAllText(_tempFilePath, payload, Utf8NoBom);
                if (File.Exists(_mainFilePath))
                    File.Copy(_mainFilePath, _backupFilePath, true);

                File.Move(_tempFilePath, _mainFilePath, true);
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    _dirty = true;
                }
                _log.LogWarning(string.Format(Texts.TurkishCulture, Texts.StoreSaveWarning, ex.Message));
            }
        }
    }

    private void LoadFromDisk()
    {
        lock (_sync)
        {
            if (TryLoadSingleFile(_mainFilePath, out var loaded) || TryLoadSingleFile(_backupFilePath, out loaded))
            {
                _db = loaded!;
                bool needGatherMigrate = _db.SchemaVersion < 3;
                bool needAllSkillsMigrate = _db.SchemaVersion < 4;
                bool needV5Migrate = _db.SchemaVersion < 5;
                if ((needAllSkillsMigrate || needV5Migrate) && File.Exists(_mainFilePath))
                {
                    try
                    {
                        string bakSuffix = needAllSkillsMigrate ? ".v3.bak" : ".v4.bak";
                        File.Copy(_mainFilePath, _mainFilePath + bakSuffix, true);
                    }
                    catch
                    {
                    }
                }

                _db.Players ??= new Dictionary<ulong, PlayerRecord>();
                foreach (var kvp in _db.Players)
                {
                    if (kvp.Value?.Branches == null)
                        continue;

                    foreach (var brKvp in kvp.Value.Branches)
                    {
                        if (brKvp.Value == null || !Enum.TryParse<BranchId>(brKvp.Key, true, out var bid))
                            continue;

                        if (needGatherMigrate)
                            brKvp.Value.MigrateGatherSlotsFromV2(bid);

                        if (needAllSkillsMigrate && brKvp.Value.Level > 0)
                            Progression.RedistributeSubskills(bid, brKvp.Value, _rng);
                        else if (needV5Migrate)
                            brKvp.Value.MigrateDeterministicSlotsFromV4(bid);
                        else
                            brKvp.Value.EnsureSlots(bid);
                    }
                }

                _db.SchemaVersion = 5;
                _dirty = true;
                return;
            }

            _db = new PlayerDatabase();
        }
    }

    private bool TryLoadSingleFile(string path, out PlayerDatabase? database)
    {
        database = null;
        if (!File.Exists(path))
            return false;

        try
        {
            string raw = File.ReadAllText(path, Utf8NoBom);
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            database = JsonSerializer.Deserialize<PlayerDatabase>(raw, JsonOptions);
            return database != null;
        }
        catch (Exception ex)
        {
            _log.LogWarning(string.Format(Texts.TurkishCulture, Texts.StoreLoadWarning, ex.Message));
            return false;
        }
    }

    private PlayerRecord GetOrCreatePlayerUnsafe(ulong platformId, string characterName)
    {
        if (!_db.Players.TryGetValue(platformId, out var player) || player == null)
        {
            player = new PlayerRecord { PlatformId = platformId, CharacterName = characterName ?? string.Empty };
            _db.Players[platformId] = player;
            _dirty = true;
        }
        else if (!string.IsNullOrWhiteSpace(characterName) && !string.Equals(player.CharacterName, characterName, StringComparison.Ordinal))
        {
            player.CharacterName = characterName;
            _dirty = true;
        }

        return player;
    }

    private void OnTimerTick(object? state)
    {
        if (!_disposed)
            FlushToDisk();
    }

    private void OnProcessExit(object? sender, EventArgs e) => FlushToDisk();

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
        _flushTimer.Dispose();
        FlushToDisk();
    }
}
