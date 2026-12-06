using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AdvancedAssist.Localization;

namespace AdvancedAssist.Storage;

// CATALOG_RECORDS
public sealed class ResourceCatalogEntry
{
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string SuggestedBranch { get; set; } = string.Empty;
    public string MainCategory { get; set; } = string.Empty;
    public string MaterialCategory { get; set; } = string.Empty;
    public int ResourceLevel { get; set; }
    public float? MaxHealth { get; set; }
    public long HitCount { get; set; }
    public long BreakCount { get; set; }
    public Dictionary<string, int> YieldCapacities { get; set; } = new();
    public List<string> DropTables { get; set; } = new();
    public List<string> Components { get; set; } = new();
}

public sealed class UnitCatalogEntry
{
    public int PrefabGuid { get; set; }
    public string PrefabName { get; set; } = string.Empty;
    public string? LocalizedName { get; set; }
    public string UnitCategory { get; set; } = string.Empty;
    public string? FactionName { get; set; }
    public bool IsVBlood { get; set; }
    public bool IsSummonOrMinion { get; set; }
    public int MaxObservedLevel { get; set; }
    public float? MaxHealth { get; set; }
    public float? PhysicalPower { get; set; }
    public float? SpellPower { get; set; }
    public float? MoveSpeed { get; set; }
    public string? BloodType { get; set; }
    public long HitCount { get; set; }
    public long KillCount { get; set; }
    public long FollowerKillCount { get; set; }
    public HashSet<string> KillingTools { get; set; } = new();
    public HashSet<string> KillingAbilities { get; set; } = new();
    public List<string> DropTables { get; set; } = new();
}

public sealed class AbilityCatalogEntry
{
    public int AbilityGuid { get; set; }
    public string AbilityName { get; set; } = string.Empty;
    public int GroupGuid { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string AttackCategory { get; set; } = string.Empty;
    public HashSet<string> UsedWithWeapons { get; set; } = new();
    public long CastCount { get; set; }
    public long HitCount { get; set; }
    public long KillCount { get; set; }
}

public sealed class ItemCatalogEntry
{
    public int ItemGuid { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public long TotalObtained { get; set; }
    public long ObtainedEvents { get; set; }
    public HashSet<string> ObservedSources { get; set; } = new();
}

public sealed class CatalogDocument
{
    public string UpdatedAtLocal { get; set; } = string.Empty;
    public int ResourceCount { get; set; }
    public int UnitCount { get; set; }
    public int AbilityCount { get; set; }
    public int ItemCount { get; set; }
    public List<ResourceCatalogEntry> Resources { get; set; } = new();
    public List<UnitCatalogEntry> Units { get; set; } = new();
    public List<AbilityCatalogEntry> Abilities { get; set; } = new();
    public List<ItemCatalogEntry> Items { get; set; } = new();
}

public sealed class Catalog
{
    // STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions PrettyJson = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly ConcurrentDictionary<int, ResourceCatalogEntry> _resources = new();
    private readonly ConcurrentDictionary<int, UnitCatalogEntry> _units = new();
    private readonly ConcurrentDictionary<int, AbilityCatalogEntry> _abilities = new();
    private readonly ConcurrentDictionary<int, ItemCatalogEntry> _items = new();
    private readonly object _sync = new();
    private volatile bool _dirty;

    public int ResourceCount => _resources.Count;
    public int UnitCount => _units.Count;
    public int AbilityCount => _abilities.Count;
    public int ItemCount => _items.Count;

    // LOAD_EXISTING
    public void LoadIfExists(string filePath)
    {
        if (!File.Exists(filePath))
            return;

        try
        {
            string json = File.ReadAllText(filePath, Utf8NoBom);
            var doc = JsonSerializer.Deserialize<CatalogDocument>(json, PrettyJson);
            if (doc == null)
                return;

            foreach (var r in doc.Resources) _resources[r.PrefabGuid] = r;
            foreach (var u in doc.Units) _units[u.PrefabGuid] = u;
            foreach (var a in doc.Abilities) _abilities[a.AbilityGuid] = a;
            foreach (var i in doc.Items) _items[i.ItemGuid] = i;
        }
        catch
        {
        }
    }

    // OBSERVATIONS
    public void ObserveTarget(TargetSnapshot? target, string suggestedBranch, bool isHit, bool isBrokenOrKilled, ActorSnapshot? actor, SourceChainSnapshot? source)
    {
        if (target == null || target.PrefabGuid == 0)
            return;

        lock (_sync)
        {
            bool isUnit = target.MainCategory == "Unit" || suggestedBranch == "Savaşçı";
            if (isUnit)
            {
                var entry = _units.GetOrAdd(target.PrefabGuid, _ => new UnitCatalogEntry
                {
                    PrefabGuid = target.PrefabGuid,
                    PrefabName = target.PrefabName,
                    UnitCategory = target.UnitCategory
                });

                if (target.UnitLevel > entry.MaxObservedLevel)
                    entry.MaxObservedLevel = target.UnitLevel;
                if (!string.IsNullOrEmpty(target.LocalizedName))
                    entry.LocalizedName = target.LocalizedName;
                if (!string.IsNullOrEmpty(target.FactionName))
                    entry.FactionName = target.FactionName;
                if (target.IsVBlood == true)
                    entry.IsVBlood = true;
                if (target.IsSummonOrMinion == true)
                    entry.IsSummonOrMinion = true;
                if (target.MaxHealth is > 0)
                    entry.MaxHealth = target.MaxHealth;
                if (target.PhysicalPower is > 0)
                    entry.PhysicalPower = target.PhysicalPower;
                if (target.SpellPower is > 0)
                    entry.SpellPower = target.SpellPower;
                if (target.MoveSpeed is > 0)
                    entry.MoveSpeed = target.MoveSpeed;
                if (!string.IsNullOrEmpty(target.BloodTypeName))
                    entry.BloodType = target.BloodTypeName;
                if (isHit)
                    entry.HitCount++;
                if (isBrokenOrKilled)
                {
                    entry.KillCount++;
                    if (source is { KilledByFollower: true })
                        entry.FollowerKillCount++;
                    if (actor != null && !string.IsNullOrEmpty(actor.DetectedToolKind))
                        entry.KillingTools.Add($"{actor.DetectedToolKind}:{actor.EquippedWeaponName}");
                    if (source != null && !string.IsNullOrEmpty(source.AbilityName))
                        entry.KillingAbilities.Add(source.AbilityName);
                }

                MergeDropTables(entry.DropTables, target.DropTables);
            }
            else
            {
                var entry = _resources.GetOrAdd(target.PrefabGuid, _ => new ResourceCatalogEntry
                {
                    PrefabGuid = target.PrefabGuid,
                    PrefabName = target.PrefabName,
                    SuggestedBranch = suggestedBranch,
                    MainCategory = target.MainCategory,
                    MaterialCategory = target.MaterialCategory,
                    ResourceLevel = target.ResourceLevel
                });

                if (target.MaxHealth is > 0)
                    entry.MaxHealth = target.MaxHealth;
                if (target.ResourceLevel > entry.ResourceLevel)
                    entry.ResourceLevel = target.ResourceLevel;
                if (isHit)
                    entry.HitCount++;
                if (isBrokenOrKilled)
                    entry.BreakCount++;

                if (target.YieldPool != null)
                {
                    for (int i = 0; i < target.YieldPool.Count; i++)
                    {
                        var y = target.YieldPool[i];
                        string key = $"{y.ItemName} ({y.ItemGuid})";
                        if (!entry.YieldCapacities.TryGetValue(key, out int prev) || y.TotalAmount > prev)
                            entry.YieldCapacities[key] = y.TotalAmount;
                    }
                }

                MergeDropTables(entry.DropTables, target.DropTables);
                if (entry.Components.Count == 0 && target.Components is { Count: > 0 })
                    entry.Components.AddRange(target.Components);
            }

            if (source is { AbilityGuid: not 0 })
                ObserveAbilityUnlocked(source.AbilityGuid, source.AbilityName, source.AbilityGroupGuid, source.AbilityGroupName, source.AttackCategory, actor?.EquippedWeaponName, false, isHit, isBrokenOrKilled);

            _dirty = true;
        }
    }

    public void ObserveAbilityCast(int abilityGuid, string abilityName, int groupGuid, string groupName, string? weaponName)
    {
        if (abilityGuid == 0)
            return;

        lock (_sync)
        {
            ObserveAbilityUnlocked(abilityGuid, abilityName, groupGuid, groupName, string.Empty, weaponName, true, false, false);
            _dirty = true;
        }
    }

    private void ObserveAbilityUnlocked(int abilityGuid, string abilityName, int groupGuid, string groupName, string attackCategory, string? weaponName, bool isCast, bool isHit, bool isKill)
    {
        var entry = _abilities.GetOrAdd(abilityGuid, _ => new AbilityCatalogEntry
        {
            AbilityGuid = abilityGuid,
            AbilityName = abilityName,
            GroupGuid = groupGuid,
            GroupName = groupName,
            AttackCategory = attackCategory
        });

        if (entry.GroupGuid == 0 && groupGuid != 0)
        {
            entry.GroupGuid = groupGuid;
            entry.GroupName = groupName;
        }

        if (string.IsNullOrEmpty(entry.AttackCategory) && !string.IsNullOrEmpty(attackCategory))
            entry.AttackCategory = attackCategory;

        if (!string.IsNullOrEmpty(weaponName) && weaponName != "Empty")
            entry.UsedWithWeapons.Add(weaponName);

        if (isCast) entry.CastCount++;
        if (isHit) entry.HitCount++;
        if (isKill) entry.KillCount++;
    }

    public void ObserveItemObtained(int itemGuid, string itemName, int amount, string? correlatedSource)
    {
        if (itemGuid == 0 || amount <= 0)
            return;

        lock (_sync)
        {
            var entry = _items.GetOrAdd(itemGuid, _ => new ItemCatalogEntry
            {
                ItemGuid = itemGuid,
                ItemName = itemName
            });

            entry.TotalObtained += amount;
            entry.ObtainedEvents++;
            if (!string.IsNullOrEmpty(correlatedSource))
                entry.ObservedSources.Add(correlatedSource);

            _dirty = true;
        }
    }

    private static void MergeDropTables(List<string> target, List<DropTableEntry>? incoming)
    {
        if (incoming == null)
            return;

        for (int i = 0; i < incoming.Count; i++)
        {
            string entry = $"{incoming[i].DropTableName} ({incoming[i].DropTableGuid}) [{incoming[i].Trigger}]";
            if (!target.Contains(entry))
                target.Add(entry);
        }
    }

    // PERSISTENCE
    public void SaveIfDirty(string filePath, bool force = false)
    {
        if (!_dirty && !force)
            return;

        CatalogDocument doc;
        lock (_sync)
        {
            _dirty = false;
            doc = new CatalogDocument
            {
                UpdatedAtLocal = DateTime.Now.ToString("dd MMMM yyyy HH:mm:ss", Messages.TurkishCulture),
                ResourceCount = _resources.Count,
                UnitCount = _units.Count,
                AbilityCount = _abilities.Count,
                ItemCount = _items.Count,
                Resources = _resources.Values.OrderBy(x => x.SuggestedBranch, StringComparer.Create(Messages.TurkishCulture, true)).ThenBy(x => x.PrefabName, StringComparer.Ordinal).ToList(),
                Units = _units.Values.OrderBy(x => x.UnitCategory, StringComparer.Ordinal).ThenBy(x => x.PrefabName, StringComparer.Ordinal).ToList(),
                Abilities = _abilities.Values.OrderBy(x => x.AttackCategory, StringComparer.Ordinal).ThenBy(x => x.AbilityName, StringComparer.Ordinal).ToList(),
                Items = _items.Values.OrderByDescending(x => x.TotalObtained).ToList()
            };
        }

        string tempPath = filePath + ".tmp";
        string payload = JsonSerializer.Serialize(doc, PrettyJson);
        File.WriteAllText(tempPath, payload, Utf8NoBom);
        File.Move(tempPath, filePath, true);
    }
}
