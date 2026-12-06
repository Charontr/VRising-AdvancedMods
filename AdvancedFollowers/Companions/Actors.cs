using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using BepInEx;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace AdvancedFollowers.Companions;
public static unsafe partial class Bridge
{
    public static void AttachFollowerToOwner(EntityManager em, Entity ownerChar, Entity spiritEntity)
    {
        if (!Exists(em, ownerChar) || !Exists(em, spiritEntity))
            return;

        if (!TryRead<Follower>(em, spiritEntity, out var follower))
            return;

        follower.Followed._Value = ownerChar;
        follower.Offset = new float2(2.55f, -1.95f);
        follower.LastOffsetUpdateTime = 999999999.0;
        follower.ModeModifiable._Value = (int)FollowMode.Unit;
        follower.Stationary._Value = false;
        TryWrite(em, spiritEntity, in follower);
    }

    public static void DetachFollowerFromOwner(EntityManager em, Entity ownerChar, Entity spiritEntity)
    {
        if (ownerChar != Entity.Null && Exists(em, ownerChar))
        {
            try
            {
                if (Bridge.Has<FollowerBuffer>(em, ownerChar))
                {
                    var buf = em.GetBuffer<FollowerBuffer>(ownerChar);
                    for (int i = buf.Length - 1; i >= 0; i--)
                    {
                        if (buf[i].Entity._Entity == spiritEntity)
                            buf.RemoveAt(i);
                    }
                }
            }
            catch
            {
            }
        }

        if (spiritEntity != Entity.Null && TryRead<Follower>(em, spiritEntity, out var follower))
        {
            follower.Followed._Value = Entity.Null;
            follower.Stationary._Value = false;
            TryWrite(em, spiritEntity, in follower);
        }
    }

    public static string ResolvePrefabName(PrefabGUID guid, World? world)
    {
        int hash = guid._Value;
        if (hash == 0)
            return string.Empty;

        if (PrefabNames.TryGetValue(hash, out string? cached))
            return cached;

        var w = world ?? GetServerWorld();
        if (w is not { IsCreated: true })
            return string.Empty;

        try
        {
            if (_prefabSystem == null || _prefabSystem.WasCollected || !_prefabSystem.World.IsCreated)
                _prefabSystem = w.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();

            if (_prefabSystem != null)
            {
                var map = _prefabSystem._PrefabLookupMap;
                if (map.IsCreated && map.GuidToEntityMap.IsCreated)
                {
                    if (map.GuidToEntityMap.ContainsKey(guid))
                    {
                        string resolved = map.GetName(guid);
                        if (!string.IsNullOrEmpty(resolved))
                        {
                            PrefabNames[hash] = resolved;
                            return resolved;
                        }
                    }

                    PrefabNames[hash] = string.Empty;
                    return string.Empty;
                }
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    // PLAYER_AND_ACTOR_RESOLUTION
    public static bool TryResolvePlayer(EntityManager em, Entity characterEntity, out PlayerActor actor)
    {
        actor = default;
        if (!TryRead<PlayerCharacter>(em, characterEntity, out var pc) || !Exists(em, pc.UserEntity))
            return false;

        if (!TryRead<User>(em, pc.UserEntity, out var user))
            return false;

        string name = pc.Name.ToString();
        if (string.IsNullOrWhiteSpace(name))
            name = user.CharacterName.ToString();

        ulong pid = user.PlatformId != 0 ? user.PlatformId : (ulong)Math.Abs(name.GetHashCode()) + 1000UL;
        actor = new PlayerActor(characterEntity, pc.UserEntity, user, pid, name);
        return true;
    }

    public static bool TryTraceRootActor(
        EntityManager em,
        Entity source,
        Entity explicitKiller,
        out PlayerActor player,
        out Entity spiritResponsible)
    {
        player = default;
        spiritResponsible = Entity.Null;

        Entity[] starts = { source, explicitKiller };
        for (int s = 0; s < starts.Length; s++)
        {
            Entity cur = starts[s];
            var visited = new HashSet<int>();
            for (int depth = 0; depth < 8 && Exists(em, cur); depth++)
            {
                if (!visited.Add(cur.Index))
                    break;

                if (TryResolvePlayer(em, cur, out player))
                    return true;

                if (Summoner.TryGetSpiritOwner(cur, out var ownerChar, out _))
                {
                    spiritResponsible = cur;
                    if (TryResolvePlayer(em, ownerChar, out player))
                        return true;
                }

                if (TryRead<Follower>(em, cur, out var fol) && fol.Followed._Value != Entity.Null && fol.Followed._Value != cur)
                {
                    if (spiritResponsible == Entity.Null)
                        spiritResponsible = cur;
                    cur = fol.Followed._Value;
                    continue;
                }

                if (TryRead<EntityOwner>(em, cur, out var eo) && eo.Owner != Entity.Null && eo.Owner != cur)
                {
                    cur = eo.Owner;
                    continue;
                }

                if (TryRead<Attach>(em, cur, out var att) && att.Parent != Entity.Null && att.Parent != cur)
                {
                    cur = att.Parent;
                    continue;
                }

                break;
            }
        }

        return false;
    }

    public static bool TryResolveUnitAttacker(EntityManager em, Entity source, out Entity unitAttacker)
    {
        unitAttacker = Entity.Null;
        Entity cur = source;
        var visited = new HashSet<int>();

        for (int depth = 0; depth < 8 && Exists(em, cur); depth++)
        {
            if (!visited.Add(cur.Index))
                break;

            if (Has<Health>(em, cur) && Has<Team>(em, cur))
            {
                unitAttacker = cur;
                return true;
            }

            if (TryRead<EntityOwner>(em, cur, out var eo) && eo.Owner != Entity.Null && eo.Owner != cur)
            {
                cur = eo.Owner;
                continue;
            }

            if (TryRead<EntityCreator>(em, cur, out var ec) && ec.Creator._Entity != Entity.Null && ec.Creator._Entity != cur)
            {
                cur = ec.Creator._Entity;
                continue;
            }

            if (TryRead<Attach>(em, cur, out var att) && att.Parent != Entity.Null && att.Parent != cur)
            {
                cur = att.Parent;
                continue;
            }

            break;
        }

        return false;
    }

    public static SpiritArchetype ClassifyArchetype(EntityManager em, Entity unitEntity, string prefabName, bool isVBlood)
    {
        if (isVBlood)
            return SpiritArchetype.VBlood;

        string u = (prefabName ?? string.Empty).ToUpperInvariant();
        if (u.Contains("HOUND") || u.Contains("DOG") || u.Contains("CAT") || u.Contains("CRITTER") ||
            u.Contains("WOLF") || u.Contains("BEAR") || u.Contains("SPIDER") || u.Contains("DEER") ||
            u.Contains("MOOSE") || u.Contains("BOAR") || u.Contains("PIG") || u.Contains("COW") ||
            u.Contains("BULL") || u.Contains("SHEEP") || u.Contains("RAM") || u.Contains("HORSE") ||
            u.Contains("CHICKEN") || u.Contains("RAT") || u.Contains("CROW") || u.Contains("TOAD") ||
            u.Contains("FROG") || u.Contains("HARPY") || u.Contains("MANTRAP") || u.Contains("MOSQUITO"))
        {
            return SpiritArchetype.Beast;
        }

        if (TryRead<EntityCategory>(em, unitEntity, out var cat))
        {
            int uCat = cat.UnitCategoryInt._Value;
            if (uCat == (int)UnitCategory.Beast) return SpiritArchetype.Beast;
            if (uCat == (int)UnitCategory.Undead) return SpiritArchetype.Undead;
            if (uCat is (int)UnitCategory.Demon or (int)UnitCategory.PvEVampire or (int)UnitCategory.ShadowVBlood) return SpiritArchetype.Demon;
            if (uCat == (int)UnitCategory.Mechanical) return SpiritArchetype.Mechanical;
            if (uCat == (int)UnitCategory.Human) return SpiritArchetype.Human;
        }

        if (u.Contains("UNDEAD") || u.Contains("SKELETON") || u.Contains("GHOUL") || u.Contains("BANSHEE"))
            return SpiritArchetype.Undead;
        if (u.Contains("GLOOMROT") || u.Contains("TURRET") || u.Contains("GOLEM") || u.Contains("PYRO") || u.Contains("TAZER"))
            return SpiritArchetype.Mechanical;
        if (u.Contains("DEMON") || u.Contains("CULTIST") || u.Contains("NIGHTMARSHAL"))
            return SpiritArchetype.Demon;

        return SpiritArchetype.Human;
    }

    // SYSTEM_CHAT_FEEDBACK
    public static void SendChat(EntityManager em, User user, string body)
    {
        try
        {
            string full = Phrases.PrefixTag + body;
            byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(full);
            if (utf8.Length > 470)
            {
                int cut = 470;
                while (cut > 0 && (utf8[cut] & 0xC0) == 0x80)
                    cut--;
                full = System.Text.Encoding.UTF8.GetString(utf8, 0, cut);
            }

            FixedString512Bytes msg = new FixedString512Bytes(full);
            ServerChatUtils.SendSystemMessageToClient(em, user, ref msg);
        }
        catch
        {
        }
    }

    public static void Reset()
    {
        _serverWorld = null;
        _prefabSystem = null;
        _gameDataSystem = null;
        PrefabNames.Clear();
        Catalog.Reset();
    }
}
