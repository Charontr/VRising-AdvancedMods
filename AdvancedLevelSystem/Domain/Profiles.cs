using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace AdvancedLevelSystem.Domain;

// PERSISTED_DATABASE
public sealed class PlayerDatabase
{
    public int SchemaVersion { get; set; } = 5;
    public string UpdatedAtUtc { get; set; } = string.Empty;
    public Dictionary<ulong, PlayerRecord> Players { get; set; } = new();
}

// PLAYER_PROFILE
public sealed class PlayerRecord
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public string UpdatedAtLocal { get; set; } = string.Empty;
    public Dictionary<string, BranchRecord> Branches { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public BranchRecord GetOrCreateBranch(BranchId branch)
    {
        string key = branch.ToString();
        if (!Branches.TryGetValue(key, out var rec) || rec == null)
        {
            rec = BranchRecord.CreateDefault();
            Branches[key] = rec;
        }

        rec.EnsureSlots(branch);
        return rec;
    }
}

// BRANCH_STATE
public sealed class BranchRecord
{
    public int Level { get; set; }
    public double CurrentXp { get; set; }
    public double TotalXpEarned { get; set; }
    public long ActionsCompleted { get; set; }
    public int FocusedSlot { get; set; } = -1;
    public List<SubskillRecord> Subskills { get; set; } = new();

    public static BranchRecord CreateDefault()
    {
        var rec = new BranchRecord();
        rec.EnsureSlots(BranchId.Lumberjack);
        return rec;
    }

    public void EnsureSlots(BranchId branch)
    {
        Subskills ??= new List<SubskillRecord>(Domain.Branches.SubskillCount);
        while (Subskills.Count < Domain.Branches.SubskillCount)
        {
            Subskills.Add(new SubskillRecord
            {
                SlotIndex = Subskills.Count,
                Level = 0,
                Value = 0.0
            });
        }

        for (int i = 0; i < Domain.Branches.SubskillCount; i++)
        {
            var sk = Subskills[i];
            var def = Domain.Branches.GetSkillDefinition(branch, (SkillSlot)i);
            if (sk.Value <= 0.0 && (sk.LegacyPercent > 0.0 || sk.Level > 0))
            {
                double computed = sk.Level > 0
                    ? Math.Round(sk.Level * ((def.MinStep + def.MaxStep) * 0.5), def.Decimals, MidpointRounding.AwayFromZero)
                    : sk.LegacyPercent;
                sk.Value = Math.Clamp(computed, 0.0, def.MaxCap);
                sk.LegacyPercent = 0.0;
            }
            else if (sk.Value > def.MaxCap)
            {
                sk.Value = def.MaxCap;
            }
        }
    }

    public void MigrateGatherSlotsFromV2(BranchId branch)
    {
        if (branch is not (BranchId.Lumberjack or BranchId.Miner or BranchId.Gardener))
            return;

        EnsureSlots(branch);
        var s0 = Subskills[0];
        var s2 = Subskills[2];

        int oldFlatLvl = s0.Level;
        int oldMultiLvl = s2.Level;
        double oldMultiVal = s2.Value;

        s0.Level = oldMultiLvl;
        s0.Value = Math.Clamp(Math.Round(oldMultiVal, 1, MidpointRounding.AwayFromZero), 0.0, 100.0);
        if (s0.Level > 0 && s0.Value <= 0.0)
            s0.Value = Math.Clamp(Math.Round(s0.Level * 0.5, 1, MidpointRounding.AwayFromZero), 0.3, 100.0);

        s2.Level = Math.Min(14, oldFlatLvl);
        s2.Value = Math.Clamp(Math.Round(s2.Level * 0.5, 1, MidpointRounding.AwayFromZero), 0.0, 7.0);

        int leftover = oldFlatLvl - s2.Level;
        if (leftover > 0)
        {
            s0.Level += leftover;
            s0.Value = Math.Clamp(Math.Round(s0.Value + leftover * 0.5, 1, MidpointRounding.AwayFromZero), 0.0, 100.0);
        }
    }

    public void MigrateDeterministicSlotsFromV4(BranchId branch)
    {
        Subskills ??= new List<SubskillRecord>(Domain.Branches.SubskillCount);
        while (Subskills.Count < Domain.Branches.SubskillCount)
            Subskills.Add(new SubskillRecord { SlotIndex = Subskills.Count });

        var cat = Domain.Branches.GetCategory(branch);
        if (cat == BranchCategory.Gather && Subskills[0].Value > 0.0)
        {
            var def = Domain.Branches.GetSkillDefinition(branch, SkillSlot.First);
            double newAvg = (def.MinStep + def.MaxStep) * 0.5;
            double scaled = Subskills[0].Value * (newAvg / 0.3);
            Subskills[0].Value = Math.Clamp(Math.Round(scaled, def.Decimals, MidpointRounding.AwayFromZero), def.MinStep, def.MaxCap);
        }

        if ((branch == BranchId.Construction || cat == BranchCategory.Craft) && Subskills[3].Value > 0.0)
        {
            var def = Domain.Branches.GetSkillDefinition(branch, SkillSlot.Fourth);
            double newAvg = (def.MinStep + def.MaxStep) * 0.5;
            double scaled = Subskills[3].Value * (newAvg / 0.3);
            Subskills[3].Value = Math.Clamp(Math.Round(scaled, def.Decimals, MidpointRounding.AwayFromZero), def.MinStep, def.MaxCap);
        }

        EnsureSlots(branch);
    }

    public double GetValue(BranchId branch, SkillSlot slot)
    {
        EnsureSlots(branch);
        int idx = (int)slot;
        if (idx < 0 || idx >= Subskills.Count)
            return 0.0;

        var def = Domain.Branches.GetSkillDefinition(branch, slot);
        return Math.Clamp(Subskills[idx].Value, 0.0, def.MaxCap);
    }

    public bool IsFullyMaxed(BranchId branch)
    {
        EnsureSlots(branch);
        for (int i = 0; i < Domain.Branches.SubskillCount; i++)
        {
            var def = Domain.Branches.GetSkillDefinition(branch, (SkillSlot)i);
            if (Subskills[i].Value < def.MaxCap - 1e-6)
                return false;
        }

        return true;
    }
}

// SUBSKILL_STATE
public sealed class SubskillRecord
{
    public int SlotIndex { get; set; }
    public int Level { get; set; }
    public double Value { get; set; }

    [JsonPropertyName("Percent")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public double LegacyPercent { get; set; }
}

// PROGRESSION_OUTCOME
public sealed class XpAwardOutcome
{
    public BranchId Branch { get; init; }
    public double GrantedXp { get; init; }
    public double CurrentXpAfter { get; init; }
    public int RequiredXpNext { get; init; }
    public int BranchLevelAfter { get; init; }
    public bool ReachedFullMastery { get; init; }
    public List<LevelUpStep> LevelUps { get; } = new();
}

public sealed class LevelUpStep
{
    public int NewBranchLevel { get; init; }
    public double[] SlotAddedValues { get; init; } = new double[Domain.Branches.SubskillCount];
}
