using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Localization;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Storage;

// BESTIARY_RECORDS
public sealed class BestiaryUnitRecord
{
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string? LocalizedName { get; set; }
    public string HudEntryType { get; set; } = string.Empty;
    public string UnitCategory { get; set; } = string.Empty;
    public int UnitLevel { get; set; }
    public bool IsVBlood { get; set; }
    public string? VBloodSpellSchool { get; set; }
    public bool IsMinion { get; set; }
    public bool HasFollower { get; set; }
    public bool HasAggroConsumer { get; set; }
    public bool HasServantEquipment { get; set; }
    public int FactionGuid { get; set; }
    public string? FactionName { get; set; }
    public string? BloodType { get; set; }
    public float MaxHealth { get; set; }
    public float PhysicalPower { get; set; }
    public float SpellPower { get; set; }
    public float PassiveHealthRegen { get; set; }
    public float MoveSpeed { get; set; }
    public bool HasLifeLeech { get; set; }
}

public sealed class BestiaryUtilityRecord
{
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public bool HasStatBuffBuffer { get; set; }
    public bool HasLifeTime { get; set; }
    public bool HasUnitSpawner { get; set; }
}

public sealed class BestiaryDocument
{
    public string ExportedAtLocal { get; set; } = string.Empty;
    public int UnitCount { get; set; }
    public int VBloodCount { get; set; }
    public int UtilityPrefabCount { get; set; }
    public List<BestiaryUnitRecord> Units { get; set; } = new();
    public List<BestiaryUtilityRecord> UtilityPrefabs { get; set; } = new();
}

public static class Bestiary
{
    // STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static int _exported;
    private static double _nextAttemptTime;

    public static bool IsExported => Volatile.Read(ref _exported) == 1;

    // LOCALIZATION_HELPER
    public static string? ResolveLocalizedUnitName(EntityManager em, Entity entity)
    {
        if (!Entities.TryRead<CharacterHUD>(em, entity, out var chud))
            return null;

        try
        {
            if (Stunlock.Localization.Localization.Initialized && Stunlock.Localization.Localization.HasKey(chud.LocalizedName))
            {
                string resolved = Stunlock.Localization.Localization.Get(chud.LocalizedName, false);
                if (!string.IsNullOrWhiteSpace(resolved))
                    return resolved.Trim();
            }
        }
        catch
        {
        }

        string rawName = chud.Name.ToString();
        return string.IsNullOrWhiteSpace(rawName) ? null : rawName.Trim();
    }

    // EXPORT_ONCE
    public static void TryExportOnce(World? world, ManualLogSource? log = null)
    {
        if (IsExported || !Worlds.IsServerWorld(world) || world == null)
            return;

        double now = Worlds.GetElapsedTime(world);
        if (now < _nextAttemptTime)
            return;

        _nextAttemptTime = now + 2.0;

        try
        {
            var sysBase = world.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>());
            var prefabSys = sysBase?.TryCast<PrefabCollectionSystem>();
            if (prefabSys == null)
                return;

            var lookup = prefabSys._PrefabLookupMap;
            if (!lookup.IsCreated || !lookup.GuidToEntityMap.IsCreated || lookup.GuidToEntityMap.Count() < 100)
                return;

            if (Interlocked.CompareExchange(ref _exported, 1, 0) != 0)
                return;

            var em = world.EntityManager;
            var units = new List<BestiaryUnitRecord>(512);
            var utilities = new List<BestiaryUtilityRecord>(128);

            var kv = lookup.GuidToEntityMap.GetKeyValueArrays(Allocator.Temp);
            try
            {
                int count = kv.Length;
                for (int i = 0; i < count; i++)
                {
                    PrefabGUID guid = kv.Keys[i];
                    Entity prefab = kv.Values[i];
                    if (guid._Value == 0 || !Entities.Exists(em, prefab))
                        continue;

                    string pName = lookup.GetName(guid);
                    if (string.IsNullOrEmpty(pName))
                        continue;

                    bool isChar = pName.StartsWith("CHAR_", StringComparison.OrdinalIgnoreCase);
                    bool isVBlood = Entities.Has<VBloodUnit>(em, prefab) || Entities.Has<VBloodConsumeSource>(em, prefab);

                    if (isChar || isVBlood)
                    {
                        var rec = BuildUnitRecord(em, world, guid._Value, pName, prefab, isVBlood);
                        units.Add(rec);
                        continue;
                    }

                    bool hasSpawner = Entities.Has<UnitSpawnerstation>(em, prefab);
                    bool hasStatBuff = Entities.Has<ModifyUnitStatBuff_DOTS>(em, prefab);
                    if (hasSpawner || hasStatBuff ||
                        pName.StartsWith("AB_BloodBuff_", StringComparison.OrdinalIgnoreCase) ||
                        pName.StartsWith("Buff_General_", StringComparison.OrdinalIgnoreCase))
                    {
                        utilities.Add(new BestiaryUtilityRecord
                        {
                            PrefabGuid = guid._Value,
                            PrefabName = pName,
                            Kind = hasSpawner ? "UnitSpawner" : "Buff",
                            HasStatBuffBuffer = hasStatBuff,
                            HasLifeTime = Entities.Has<LifeTime>(em, prefab),
                            HasUnitSpawner = hasSpawner
                        });
                    }
                }
            }
            finally
            {
                if (kv.Keys.IsCreated)
                    kv.Dispose();
            }

            string outDir = Settings.Instance.OutputDirectory;
            Directory.CreateDirectory(outDir);
            string filePath = Path.Combine(outDir, "bestiary.json");
            string tempPath = filePath + ".tmp";

            var doc = new BestiaryDocument
            {
                ExportedAtLocal = DateTime.Now.ToString("dd MMMM yyyy HH:mm:ss", Messages.TurkishCulture),
                UnitCount = units.Count,
                VBloodCount = units.Count(u => u.IsVBlood),
                UtilityPrefabCount = utilities.Count,
                Units = units.OrderByDescending(u => u.IsVBlood).ThenBy(u => u.UnitLevel).ThenBy(u => u.PrefabName, StringComparer.Ordinal).ToList(),
                UtilityPrefabs = utilities.OrderBy(u => u.Kind, StringComparer.Ordinal).ThenBy(u => u.PrefabName, StringComparer.Ordinal).ToList()
            };

            File.WriteAllText(tempPath, JsonSerializer.Serialize(doc, PrettyJson), Utf8NoBom);
            File.Move(tempPath, filePath, true);

            Recorder.Instance?.Emit(new TelemetryEvent
            {
                ServerTime = Math.Round(now, 3),
                World = world.Name,
                EventType = "BESTIARY_EXPORTED",
                SuggestedBranch = "TakipçiAtlası",
                Extra = new()
                {
                    ["bestiaryFile"] = filePath,
                    ["unitCount"] = doc.UnitCount,
                    ["vBloodCount"] = doc.VBloodCount,
                    ["utilityPrefabCount"] = doc.UtilityPrefabCount
                }
            }, true);

            log?.LogInfo(string.Format(Messages.TurkishCulture, Messages.BestiaryExported, doc.UnitCount, doc.UtilityPrefabCount, filePath));
        }
        catch (Exception ex)
        {
            Interlocked.Exchange(ref _exported, 0);
            Recorder.Instance?.RecordError("BestiaryExport", ex);
        }
    }

    private static BestiaryUnitRecord BuildUnitRecord(EntityManager em, World world, int guidVal, string pName, Entity prefab, bool isVBlood)
    {
        var rec = new BestiaryUnitRecord
        {
            PrefabGuid = guidVal,
            PrefabName = pName,
            LocalizedName = ResolveLocalizedUnitName(em, prefab),
            IsVBlood = isVBlood,
            IsMinion = Entities.Has<Minion>(em, prefab) || Entities.Has<IsMinion>(em, prefab),
            HasFollower = Entities.Has<Follower>(em, prefab),
            HasAggroConsumer = Entities.Has<AggroConsumer>(em, prefab),
            HasServantEquipment = Entities.Has<ServantEquipment>(em, prefab),
            HasLifeLeech = Entities.Has<LifeLeech>(em, prefab)
        };

        if (Entities.TryRead<CharacterHUD>(em, prefab, out var chud))
            rec.HudEntryType = chud.PrefabType.ToString();

        if (Entities.TryRead<EntityCategory>(em, prefab, out var cat))
            rec.UnitCategory = cat.UnitCategory.ToString();

        if (Entities.TryRead<UnitLevel>(em, prefab, out var ul))
            rec.UnitLevel = ul.Level._Value;

        if (Entities.TryRead<VBloodConsumeSource>(em, prefab, out var vcs) && vcs.SpellSchool._Value != 0)
            rec.VBloodSpellSchool = Worlds.ResolvePrefabName(vcs.SpellSchool, world);

        if (Entities.TryRead<FactionReference>(em, prefab, out var fac) && fac.FactionGuid._Value._Value != 0)
        {
            rec.FactionGuid = fac.FactionGuid._Value._Value;
            rec.FactionName = Worlds.ResolvePrefabName(fac.FactionGuid._Value, world);
        }

        if (Entities.TryRead<Blood>(em, prefab, out var blood) && blood.BloodType._Value != 0)
            rec.BloodType = Worlds.ResolvePrefabName(blood.BloodType, world);

        if (Entities.TryRead<Health>(em, prefab, out var hp))
            rec.MaxHealth = MathF.Round(hp.MaxHealth._Value, 2);

        if (Entities.TryRead<UnitStats>(em, prefab, out var stats))
        {
            rec.PhysicalPower = MathF.Round(stats.PhysicalPower._Value, 2);
            rec.SpellPower = MathF.Round(stats.SpellPower._Value, 2);
            rec.PassiveHealthRegen = MathF.Round(stats.PassiveHealthRegen._Value, 2);
        }

        if (Entities.TryRead<Movement>(em, prefab, out var mov))
            rec.MoveSpeed = MathF.Round(mov.Speed._Value, 2);

        return rec;
    }

    public static void Reset()
    {
        Interlocked.Exchange(ref _exported, 0);
        _nextAttemptTime = 0.0;
    }
}
