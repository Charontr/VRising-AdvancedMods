using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Roster;

public sealed partial class Vault : IDisposable
{
    // SINGLETON
    public static Vault? Instance { get; private set; }

    // JSON_CONFIG
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions PrettyOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly JsonSerializerOptions CompactOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // SERVER_STATE
    private sealed class PendingHudWrite
    {
        public ulong PlatformId;
        public HudSnapshotDocument Doc = null!;
    }

    private readonly ConcurrentDictionary<ulong, PlayerSoulProfile> _profiles = new();
    private readonly object _saveLock = new();
    private readonly ManualLogSource? _log;
    private readonly string _dataDir;
    private readonly string _profilesPath;
    private volatile bool _dirty;
    private DateTime _lastDiskSaveUtc = DateTime.MinValue;
    private long _hudSequence = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 100L;
    private PendingHudWrite? _pendingHudWrite;
    private int _hudWorkerBusy;
    private int _saveWorkerBusy;

    public int ProfileCount => _profiles.Count;
    public ICollection<PlayerSoulProfile> AllProfiles => _profiles.Values;

    // CLIENT_READER_CACHE
    private static volatile HudSnapshotDocument _clientCachedSnapshot = new();
    private static volatile bool _inProcessServerActive;
    private static DateTime _lastClientPollUtc = DateTime.MinValue;
    private static int _clientPollBusy;

    public static HudSnapshotDocument ClientSnapshot => _clientCachedSnapshot;

    // INITIALIZATION
    public Vault(string dataDir, ManualLogSource? log)
    {
        _dataDir = dataDir;
        _log = log;
        Directory.CreateDirectory(_dataDir);
        _profilesPath = Path.Combine(_dataDir, "profiles.json");
        LoadProfiles();
        Instance = this;
    }

    private void LoadProfiles()
    {
        if (!File.Exists(_profilesPath))
            return;

        try
        {
            string raw = File.ReadAllText(_profilesPath, Utf8NoBom);
            var db = JsonSerializer.Deserialize<ProfilesDatabase>(raw, PrettyOptions);
            if (db?.Profiles == null)
                return;

            for (int i = 0; i < db.Profiles.Count; i++)
            {
                var p = db.Profiles[i];
                p.ActiveSlotIndex = -1;
                NormalizeSlots(p);
                _profiles[p.PlatformId] = p;
            }
        }
        catch (Exception ex)
        {
            _log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Vault), ex.Message));
        }
    }

    // PROFILE_ACCESS
    public PlayerSoulProfile GetOrCreateProfile(ulong platformId, string characterName)
    {
        var profile = _profiles.GetOrAdd(platformId, id => new PlayerSoulProfile
        {
            PlatformId = id,
            CharacterName = characterName ?? string.Empty
        });

        if (!string.IsNullOrWhiteSpace(characterName) && profile.CharacterName != characterName)
        {
            profile.CharacterName = characterName;
            _dirty = true;
        }

        return profile;
    }

    public static void NormalizeSlots(PlayerSoulProfile profile)
    {
        profile.SummonCooldownUntilUnixMs = 0;
        Filters.EnsureNormalized(profile);

        if (profile.Pool.Count == 0)
        {
            profile.SelectedSlotIndex = 0;
            profile.ActiveSlotIndex = -1;
            return;
        }

        profile.SelectedSlotIndex = Math.Clamp(profile.SelectedSlotIndex, 0, profile.Pool.Count - 1);
        if (profile.ActiveSlotIndex >= profile.Pool.Count)
            profile.ActiveSlotIndex = -1;

        int maxLv = Formulas.GetMaxSpiritLevel();
        for (int i = 0; i < profile.Pool.Count; i++)
        {
            var sp = profile.Pool[i];
            sp.Level = Math.Clamp(sp.Level, 1, maxLv);
            if (sp.Level >= maxLv)
                sp.CurrentXp = 0.0;
        }
    }

    public void MarkDirty()
    {
        _dirty = true;
    }

    // PERSISTENCE_FLUSH
    public void FlushIfDirtyThrottled(bool force = false)
    {
        if (!_dirty && !force)
            return;

        DateTime now = DateTime.UtcNow;
        if (!force && (now - _lastDiskSaveUtc).TotalSeconds < 8.0)
            return;

        if (!force)
        {
            if (Interlocked.CompareExchange(ref _saveWorkerBusy, 1, 0) != 0)
                return;

            _lastDiskSaveUtc = now;
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                try
                {
                    SaveProfilesToDiskCore(false);
                }
                finally
                {
                    Interlocked.Exchange(ref _saveWorkerBusy, 0);
                }
            }, null);
            return;
        }

        SaveProfilesToDiskCore(true);
    }

    private bool SaveProfilesToDiskCore(bool force)
    {
        lock (_saveLock)
        {
            if (!_dirty && !force)
                return true;

            try
            {
                _dirty = false;
                _lastDiskSaveUtc = DateTime.UtcNow;

                var db = new ProfilesDatabase
                {
                    SavedAtLocal = DateTime.Now.ToString("dd MMMM yyyy HH:mm:ss", Phrases.Turkish),
                    Profiles = _profiles.Values.OrderBy(p => p.PlatformId).ToList()
                };

                string json = JsonSerializer.Serialize(db, PrettyOptions);
                WriteAtomicText(_profilesPath, json);
                return true;
            }
            catch (Exception ex)
            {
                _dirty = true;
                _log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Vault), ex.Message));
                return false;
            }
        }
    }

    public bool PersistCargo()
    {
        _dirty = true;
        return SaveProfilesToDiskCore(true);
    }

    public void Dispose()
    {
        FlushIfDirtyThrottled(true);
    }
}
