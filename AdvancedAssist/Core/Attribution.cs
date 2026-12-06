using System;
using System.Collections.Generic;
using AdvancedAssist.Configuration;
using AdvancedAssist.Storage;
using ProjectM;
using ProjectM.Network;
using Unity.Entities;

namespace AdvancedAssist.Core;

public static class Attribution
{
    // ROOT_ACTOR_RESOLUTION
    public static (Entity RootActor, SourceChainSnapshot SourceChain) TraceSource(EntityManager em, Entity directSource, Entity explicitActor, World? world)
    {
        var chain = new SourceChainSnapshot
        {
            DirectEntityId = Entities.FormatEntity(directSource)
        };

        if (Entities.Exists(em, directSource))
        {
            var directGuid = Entities.ReadPrefabGuid(em, directSource);
            chain.DirectPrefabGuid = directGuid._Value;
            chain.DirectPrefabName = Worlds.ResolvePrefabName(directGuid, world);
            if (Entities.TryRead<EntityCategory>(em, directSource, out var dCat))
                chain.DirectCategory = dCat.MainCategory.ToString();
        }

        var visited = new HashSet<int>();
        Entity current = directSource;
        Entity resolvedPlayer = Entity.Null;
        Entity lastValidOwner = explicitActor;

        for (int depth = 0; depth < 10 && Entities.Exists(em, current); depth++)
        {
            if (!visited.Add(current.Index))
                break;

            var cGuid = Entities.ReadPrefabGuid(em, current);
            string cName = Worlds.ResolvePrefabName(cGuid, world);
            chain.Chain.Add($"{Entities.FormatEntity(current)}:{cName}({cGuid._Value})");

            if (chain.AbilityGuid == 0 && Entities.TryRead<AbilityOwner>(em, current, out var abOwner))
            {
                Entity abEnt = abOwner.Ability._Entity;
                Entity grpEnt = abOwner.AbilityGroup._Entity;
                if (Entities.Exists(em, abEnt))
                {
                    var abGuid = Entities.ReadPrefabGuid(em, abEnt);
                    chain.AbilityGuid = abGuid._Value;
                    chain.AbilityName = Worlds.ResolvePrefabName(abGuid, world);
                }

                if (Entities.Exists(em, grpEnt))
                {
                    var grpGuid = Entities.ReadPrefabGuid(em, grpEnt);
                    chain.AbilityGroupGuid = grpGuid._Value;
                    chain.AbilityGroupName = Worlds.ResolvePrefabName(grpGuid, world);
                }
            }

            if (chain.AbilityGuid == 0 && cName.StartsWith("AB_", StringComparison.OrdinalIgnoreCase))
            {
                chain.AbilityGuid = cGuid._Value;
                chain.AbilityName = cName;
            }

            if (Entities.Has<PlayerCharacter>(em, current))
            {
                resolvedPlayer = current;
                break;
            }

            lastValidOwner = current;

            if (Entities.TryRead<Follower>(em, current, out var fol) && fol.Followed._Value != Entity.Null && fol.Followed._Value != current)
            {
                chain.KilledByFollower = true;
                chain.FollowerEntityId ??= Entities.FormatEntity(current);
                chain.FollowerPrefabGuid ??= cGuid._Value;
                chain.FollowerPrefabName ??= cName;
                current = fol.Followed._Value;
                continue;
            }

            if (Entities.Has<Minion>(em, current) || Entities.Has<IsMinion>(em, current))
            {
                chain.KilledByFollower = true;
                chain.FollowerEntityId ??= Entities.FormatEntity(current);
                chain.FollowerPrefabGuid ??= cGuid._Value;
                chain.FollowerPrefabName ??= cName;
            }

            if (Entities.TryRead<EntityOwner>(em, current, out var eo) && eo.Owner != Entity.Null && eo.Owner != current)
            {
                current = eo.Owner;
                continue;
            }

            if (Entities.TryRead<Attach>(em, current, out var att) && att.Parent != Entity.Null && att.Parent != current)
            {
                current = att.Parent;
                continue;
            }

            break;
        }

        if (resolvedPlayer == Entity.Null && Entities.Exists(em, explicitActor))
        {
            if (Entities.Has<PlayerCharacter>(em, explicitActor))
            {
                resolvedPlayer = explicitActor;
            }
            else if (Entities.TryRead<Follower>(em, explicitActor, out var exFol) && Entities.Has<PlayerCharacter>(em, exFol.Followed._Value))
            {
                var exGuid = Entities.ReadPrefabGuid(em, explicitActor);
                chain.KilledByFollower = true;
                chain.FollowerEntityId ??= Entities.FormatEntity(explicitActor);
                chain.FollowerPrefabGuid ??= exGuid._Value;
                chain.FollowerPrefabName ??= Worlds.ResolvePrefabName(exGuid, world);
                resolvedPlayer = exFol.Followed._Value;
            }
            else if (Entities.TryRead<EntityOwner>(em, explicitActor, out var exOwner) && Entities.Has<PlayerCharacter>(em, exOwner.Owner))
            {
                resolvedPlayer = exOwner.Owner;
            }
        }

        Entity finalActor = resolvedPlayer != Entity.Null ? resolvedPlayer : (Entities.Exists(em, explicitActor) ? explicitActor : lastValidOwner);
        chain.AttackCategory = ClassifyAttackSource(chain.AbilityName, chain.AbilityGroupName, chain.DirectPrefabName);
        return (finalActor, chain);
    }

    // ACTOR_SNAPSHOT
    public static ActorSnapshot? BuildActorSnapshot(EntityManager em, Entity actorEntity, World? world, double serverTime)
    {
        if (!Entities.Exists(em, actorEntity))
            return null;

        var guid = Entities.ReadPrefabGuid(em, actorEntity);
        var snap = new ActorSnapshot
        {
            EntityId = Entities.FormatEntity(actorEntity),
            PrefabGuid = guid._Value,
            PrefabName = Worlds.ResolvePrefabName(guid, world),
            Position = Entities.ReadPosition(em, actorEntity)
        };

        if (Entities.TryRead<PlayerCharacter>(em, actorEntity, out var pc))
        {
            snap.IsPlayer = true;
            snap.CharacterName = pc.Name.ToString();
            snap.UserEntityId = Entities.FormatEntity(pc.UserEntity);

            if (Entities.TryRead<User>(em, pc.UserEntity, out var user))
            {
                snap.PlatformId = user.PlatformId;
                if (string.IsNullOrEmpty(snap.CharacterName))
                    snap.CharacterName = user.CharacterName.ToString();
            }
        }

        if (Entities.TryRead<Equipment>(em, actorEntity, out var eq))
        {
            var weaponGuid = eq.WeaponSlot.SlotId;
            var grimoireGuid = eq.GrimoireSlot.SlotId;
            snap.EquippedWeaponGuid = weaponGuid._Value;
            snap.EquippedWeaponName = Worlds.ResolvePrefabName(weaponGuid, world);
            snap.DetectedToolKind = ClassifyWeaponOrTool(snap.EquippedWeaponName);
            snap.EquippedGrimoireGuid = grimoireGuid._Value;
            snap.EquippedGrimoireName = Worlds.ResolvePrefabName(grimoireGuid, world);
            snap.WeaponLevel = MathF.Round(eq.WeaponLevel._Value, 2);
            snap.ArmorLevel = MathF.Round(eq.ArmorLevel._Value, 2);
            snap.SpellLevel = MathF.Round(eq.SpellLevel._Value, 2);
            snap.FullGearLevel = MathF.Round(snap.WeaponLevel + snap.ArmorLevel + snap.SpellLevel, 2);
        }

        var lastCast = Correlation.GetLastCast(actorEntity, serverTime);
        if (lastCast != null)
        {
            snap.LastCastAbilityGuid = lastCast.AbilityGuid;
            snap.LastCastAbilityName = lastCast.AbilityName;
            snap.LastCastGroupGuid = lastCast.AbilityGroupGuid;
            snap.LastCastGroupName = lastCast.AbilityGroupName;
        }

        return snap;
    }

    // TARGET_SNAPSHOT
    public static TargetSnapshot? BuildTargetSnapshot(EntityManager em, Entity targetEntity, World? world, bool includeComponentDump)
    {
        if (!Entities.Exists(em, targetEntity))
            return null;

        var guid = Entities.ReadPrefabGuid(em, targetEntity);
        var snap = new TargetSnapshot
        {
            EntityId = Entities.FormatEntity(targetEntity),
            PrefabGuid = guid._Value,
            PrefabName = Worlds.ResolvePrefabName(guid, world),
            Position = Entities.ReadPosition(em, targetEntity),
            YieldPool = Entities.ReadYieldBuffer(em, targetEntity, world),
            DropTables = Entities.ReadDropTables(em, targetEntity, world)
        };

        if (Entities.TryRead<EntityCategory>(em, targetEntity, out var cat))
        {
            snap.MainCategory = cat.MainCategory.ToString();
            snap.MaterialCategory = cat.MaterialCategory.ToString();
            snap.UnitCategory = cat.UnitCategory.ToString();
            snap.StructureCategory = cat.StructureCategory.ToString();
            snap.ResourceLevel = cat.ResourceLevel._Value;
        }

        if (Entities.TryRead<UnitLevel>(em, targetEntity, out var ul))
            snap.UnitLevel = ul.Level._Value;

        string? locName = Bestiary.ResolveLocalizedUnitName(em, targetEntity);
        if (!string.IsNullOrEmpty(locName))
            snap.LocalizedName = locName;

        bool isVBlood = Entities.Has<VBloodUnit>(em, targetEntity) || Entities.Has<VBloodConsumeSource>(em, targetEntity);
        bool isMinion = Entities.Has<Minion>(em, targetEntity) || Entities.Has<IsMinion>(em, targetEntity);
        bool hasFollower = Entities.Has<Follower>(em, targetEntity);
        if (snap.MainCategory == "Unit" || isVBlood || isMinion || hasFollower)
        {
            snap.IsVBlood = isVBlood;
            snap.IsSummonOrMinion = isMinion;
            snap.HasFollowerComponent = hasFollower;
        }

        if (Entities.TryRead<FactionReference>(em, targetEntity, out var facRef) && facRef.FactionGuid._Value._Value != 0)
            snap.FactionName = Worlds.ResolvePrefabName(facRef.FactionGuid._Value, world);

        if (Entities.TryRead<UnitStats>(em, targetEntity, out var uStats))
        {
            snap.PhysicalPower = MathF.Round(uStats.PhysicalPower._Value, 2);
            snap.SpellPower = MathF.Round(uStats.SpellPower._Value, 2);
            snap.PassiveHealthRegen = MathF.Round(uStats.PassiveHealthRegen._Value, 2);
        }

        if (Entities.TryRead<Movement>(em, targetEntity, out var mov))
            snap.MoveSpeed = MathF.Round(mov.Speed._Value, 2);

        if (Entities.TryRead<Team>(em, targetEntity, out var team))
        {
            snap.TeamValue = team.Value;
            snap.TeamFactionIndex = team.FactionIndex;
        }

        if (Entities.TryRead<Health>(em, targetEntity, out var hp))
        {
            snap.HealthBefore = MathF.Round(hp.Value, 2);
            snap.HealthAfter = MathF.Round(hp.Value, 2);
            snap.MaxHealth = MathF.Round(hp.MaxHealth._Value, 2);
            snap.IsDeadAfter = hp.IsDead;
        }

        if (Entities.TryRead<Blood>(em, targetEntity, out var blood) && blood.BloodType._Value != 0)
        {
            snap.BloodTypeName = Worlds.ResolvePrefabName(blood.BloodType, world);
            snap.BloodQuality = MathF.Round(blood.Quality, 2);
        }

        if (includeComponentDump && Settings.Instance.IncludeComponentDump.Value)
            snap.Components = Entities.ReadComponentNames(em, targetEntity);

        return snap;
    }

    // CLASSIFIERS
    public static string ClassifyWeaponOrTool(string weaponPrefabName)
    {
        if (string.IsNullOrEmpty(weaponPrefabName) || weaponPrefabName == "Empty")
            return "Unarmed";

        string u = weaponPrefabName.ToUpperInvariant();
        if (u.Contains("AXE")) return "Axe";
        if (u.Contains("MACE")) return "Mace";
        if (u.Contains("GREATSWORD")) return "Greatsword";
        if (u.Contains("SWORD")) return "Sword";
        if (u.Contains("SPEAR")) return "Spear";
        if (u.Contains("SLASHER")) return "Slashers";
        if (u.Contains("REAPER") || u.Contains("SCYTHE")) return "Reaper";
        if (u.Contains("CROSSBOW")) return "Crossbow";
        if (u.Contains("LONGBOW") || u.Contains("BOW")) return "Longbow";
        if (u.Contains("PISTOL")) return "Pistols";
        if (u.Contains("WHIP")) return "Whip";
        if (u.Contains("CLAW")) return "Claws";
        if (u.Contains("DAGGER")) return "Daggers";
        if (u.Contains("TWINBLADE")) return "Twinblades";
        if (u.Contains("FISHINGPOLE")) return "FishingPole";
        return "WeaponOther";
    }

    public static string ClassifyAttackSource(string abilityName, string groupName, string directName)
    {
        string combined = $"{abilityName}|{groupName}|{directName}".ToUpperInvariant();
        if (combined.Contains("AB_INTERACT_", StringComparison.Ordinal))
            return "Interaction";

        if (combined.Contains("UNARMED", StringComparison.Ordinal))
            return "UnarmedAttack";

        string[] weaponTokens =
        {
            "AB_AXE_", "AB_MACE_", "AB_SWORD_", "AB_GREATSWORD_", "AB_SPEAR_",
            "AB_SLASHER", "AB_REAPER_", "AB_CROSSBOW_", "AB_LONGBOW_", "AB_PISTOL",
            "AB_WHIP_", "AB_CLAW", "AB_DAGGER", "AB_TWINBLADE", "MELEEATTACK", "WEAPON_"
        };

        for (int i = 0; i < weaponTokens.Length; i++)
        {
            if (combined.Contains(weaponTokens[i], StringComparison.Ordinal))
                return "WeaponAbility";
        }

        if (combined.Contains("BEAR_") || combined.Contains("WOLF_") || combined.Contains("RAT_") || combined.Contains("BAT_") || combined.Contains("SHAPESHIFT"))
            return "ShapeshiftAbility";

        if (combined.Contains("AB_"))
            return "SpellAbility";

        return "UnknownSource";
    }

    public static string SuggestSkillBranch(TargetSnapshot? target)
    {
        if (target == null)
            return "Belirsiz";

        string mat = target.MaterialCategory;
        string main = target.MainCategory;
        string pName = target.PrefabName.ToUpperInvariant();

        if (mat == "Wood")
            return "Oduncu";

        if (mat == "Mineral" || mat == "MassiveResource")
            return "Madenci";

        if (mat == "Vegetation")
            return "Bahçıvan";

        if (main == "Unit" || (target.UnitCategory != "None" && !string.IsNullOrEmpty(target.UnitCategory)))
            return "Savaşçı";

        if (pName.StartsWith("RESOURCE_DROP_", StringComparison.Ordinal))
            return "YerdenToplama";

        if (target.YieldPool is { Count: > 0 })
        {
            if (pName.Contains("TREE") || pName.Contains("PINE") || pName.Contains("BIRCH") || pName.Contains("OAK") || pName.Contains("CYPRESS") || pName.Contains("LUMBER"))
                return "Oduncu";

            if (pName.Contains("ROCK") || pName.Contains("STONE") || pName.Contains("VEIN") || pName.Contains("ORE") || pName.Contains("COPPER") || pName.Contains("IRON") || pName.Contains("SILVER") || pName.Contains("GOLD") || pName.Contains("SULPHUR") || pName.Contains("QUARTZ"))
                return "Madenci";

            if (pName.Contains("PLANT") || pName.Contains("GRASS") || pName.Contains("BUSH") || pName.Contains("FLOWER") || pName.Contains("HERB") || pName.Contains("SHRUB") || pName.Contains("COTTON") || pName.Contains("SUNFLOWER") || pName.Contains("BLOODROSE") || pName.Contains("MUSHROOM") || pName.Contains("SAPLING"))
                return "Bahçıvan";
        }

        if (main == "Resource")
            return "KırılabilirNesne";

        if (main == "Structure")
            return "Yapı";

        return "Genel";
    }

    public static bool IsPlayerInvolved(EntityManager em, ActorSnapshot? actor, Entity target)
    {
        if (actor is { IsPlayer: true })
            return true;

        if (Entities.Has<PlayerCharacter>(em, target))
            return true;

        if (Entities.TryRead<Follower>(em, target, out var fol) && Entities.Has<PlayerCharacter>(em, fol.Followed._Value))
            return true;

        return false;
    }
}
