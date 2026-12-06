using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Metamorph
{
    // MOUNT_MASTERY_TICK
    private static bool TickMountMastery(EntityManager em, in ResolvedPlayer player, TraverseTracker tr, float moved, float dt)
    {
        if (!Runtime.TryRead<Mounter>(em, player.CharacterEntity, out var mounter) ||
            mounter.MountEntity == Entity.Null ||
            !Runtime.Exists(em, mounter.MountEntity))
        {
            return false;
        }

        var (speedPct, agilPct, waterPct, _, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, BranchId.Cavalry);

        if (waterPct > 0.05)
            ExtendHorseWaterDuration(em, mounter.MountEntity, (float)waterPct, dt);

        if (moved >= 1.2f)
        {
            bool galloping = mounter.IsGalopping;
            tr.MountMeters += moved * (galloping ? 1.22 : 1.0);
            if (tr.MountMeters >= 34.0)
            {
                int chunks = (int)(tr.MountMeters / 34.0);
                tr.MountMeters -= chunks * 34.0;
                double rawXp = (12.5 + (galloping ? 2.5 : 0.0)) * chunks;
                var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, BranchId.Cavalry, rawXp, chunks);
                Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, outcome, false, galloping ? Texts.TagGallop : string.Empty);
            }
        }

        return true;
    }

    private static void ExtendHorseWaterDuration(EntityManager em, Entity horse, float waterSavePct, float dt)
    {
        float refund = dt * (waterSavePct / (100f + waterSavePct));
        if (TryRefundMountBuffFeedTime(em, horse, refund))
            return;

        try
        {
            if (!Runtime.Has<BuffBuffer>(em, horse))
                return;

            var buffs = em.GetBuffer<BuffBuffer>(horse);
            for (int i = 0; i < buffs.Length; i++)
            {
                if (TryRefundMountBuffFeedTime(em, buffs[i].Entity, refund))
                    return;
            }
        }
        catch
        {
        }
    }

    private static bool TryRefundMountBuffFeedTime(EntityManager em, Entity target, float refund)
    {
        if (!Runtime.TryRead<MountBuff>(em, target, out var mb) || !mb.IsFed || mb.FeedProgressTime <= 0.1f)
            return false;

        mb.FeedProgressTime = MathF.Max(0f, mb.FeedProgressTime - refund);
        Runtime.TryWrite(em, target, in mb);
        return true;
    }

    // DAMAGE_MITIGATION
    public static float GetIncomingDamageMitigation(EntityManager em, World world, Entity victimEntity)
    {
        if (Runtime.TryRead<Mountable>(em, victimEntity, out var mountable) &&
            mountable.Mounter != Entity.Null &&
            Resolver.TryBuildResolvedPlayer(em, world, mountable.Mounter, out var mountOwner))
        {
            return (float)Store.Instance.GetSkillValue(mountOwner.PlatformId, mountOwner.CharacterName, BranchId.Cavalry, SkillSlot.Fourth);
        }

        if (!Resolver.TryBuildResolvedPlayer(em, world, victimEntity, out var player))
            return 0f;

        if (Runtime.TryRead<Mounter>(em, victimEntity, out var mounter) && mounter.MountEntity != Entity.Null && Runtime.Exists(em, mounter.MountEntity))
            return (float)Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, BranchId.Cavalry, SkillSlot.Fourth);

        if (!TryDetectActiveShapeshiftForm(em, world, victimEntity, out var formBranch))
            return 0f;

        var defSlot = formBranch switch
        {
            BranchId.WolfForm => SkillSlot.Third,
            BranchId.BearForm => SkillSlot.First,
            BranchId.RatForm => SkillSlot.Second,
            BranchId.BatForm => SkillSlot.Third,
            _ => SkillSlot.First
        };

        return (float)Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, formBranch, defSlot);
    }

}
