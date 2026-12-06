using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedFollowers.Companions;

public static partial class Auras
{
    // ABILITY_COOLDOWN_BLESSINGS
    public static void ProcessAbilityCastStarted(EntityManager em, World world, AbilityCastStartedEvent ev)
    {
        if (!Bridge.Exists(em, ev.Character) || !Bridge.Exists(em, ev.AbilityGroup))
            return;

        if (Summoner.TryGetSessionBySpiritEntity(ev.Character, out var spiritSession))
        {
            var g = spiritSession.GearSummary;
            float p = Math.Clamp(g.EffectPotency, 0.25f, 1.00f);
            float arcaneBonus = (g.EffectFlags & (SpiritGearEffects.ArcaneResonance | SpiritGearEffects.ScholarFocus)) != 0 ? (0.03f + 0.05f * p) : 0f;
            float haste = Math.Clamp(g.AttackSpeedPercent * 0.005f + arcaneBonus, 0f, 0.32f);
            if (haste > 0.01f)
                ShortenGroupCooldown(em, world, ev.AbilityGroup, haste);

            return;
        }

        if (!Bridge.TryResolvePlayer(em, ev.Character, out var player))
            return;

        if (!Summoner.TryGetActiveSession(player.PlatformId, out var pSession) || pSession.IsBatPhased)
            return;

        var profile = Vault.Instance?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (profile == null || pSession.SlotIndex < 0 || pSession.SlotIndex >= profile.Pool.Count)
            return;

        var spirit = profile.Pool[pSession.SlotIndex];
        var syn = Blessings.EvaluateSynergies(profile.Pool, Knobs.Instance.MaxPoolSize.Value);

        string abName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, ev.Ability), world).ToUpperInvariant();
        bool isWeaponSkill = abName.Contains("AXE") || abName.Contains("SWORD") || abName.Contains("MACE") ||
                             abName.Contains("SPEAR") || abName.Contains("SLASHER") || abName.Contains("REAPER") ||
                             abName.Contains("CROSSBOW") || abName.Contains("LONGBOW") || abName.Contains("PISTOL") ||
                             abName.Contains("GREATSWORD") || abName.Contains("WHIP") || abName.Contains("DAGGER") ||
                             abName.Contains("CLAW") || abName.Contains("TWINBLADE");

        float cdReductionPct = syn.HasBattleTactics ? 0.05f : 0f;
        int pGearScore = (int)MathF.Round(pSession.GearSummary.TotalGearLevel);
        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            int bid = spirit.BlessingIds[b];
            var (p, _) = Blessings.GetScaledValues(bid, pGearScore, spirit.PrestigeStars);
            if (bid == (int)BlessingKind.BladeTempo && isWeaponSkill)
                cdReductionPct += p * 0.01f;
            else if (bid == (int)BlessingKind.ChronoSpell && !isWeaponSkill)
                cdReductionPct += p * 0.01f;
        }

        if (cdReductionPct > 0.01f)
            ShortenGroupCooldown(em, world, ev.AbilityGroup, Math.Min(0.40f, cdReductionPct));
    }

    // PERIODIC_PLAYER_AURAS
    public static void TickPlayerPeriodicBlessings(
        EntityManager em,
        World world,
        in PlayerActor player,
        PlayerSoulProfile profile,
        ActiveSpiritSession session,
        float dt)
    {
        if (session.SlotIndex < 0 || session.SlotIndex >= profile.Pool.Count)
            return;

        double now = Bridge.GetServerTime(world);
        TickExpiredChills(em, now);

        var spirit = profile.Pool[session.SlotIndex];
        var syn = Blessings.EvaluateSynergies(profile.Pool, Knobs.Instance.MaxPoolSize.Value);

        float moveBonusPct = syn.HasPackInstinct ? 0.05f : 0f;
        float oocHealPerSec = 0f;
        float sunDecayPct = 0f;
        float bloodSavePct = 0f;

        int gearScore = (int)MathF.Round(session.GearSummary.TotalGearLevel);
        for (int b = 0; b < spirit.BlessingIds.Count; b++)
        {
            int bid = spirit.BlessingIds[b];
            var (p, _) = Blessings.GetScaledValues(bid, gearScore, spirit.PrestigeStars);
            switch ((BlessingKind)bid)
            {
                case BlessingKind.WindStep:
                    moveBonusPct += p * 0.01f;
                    break;
                case BlessingKind.TitanHeart:
                    oocHealPerSec += p;
                    break;
                case BlessingKind.SunShroud:
                    sunDecayPct += p * 0.01f;
                    break;
                case BlessingKind.NobleVein:
                    bloodSavePct += p * 0.01f;
                    break;
            }
        }

        ApplyPlayerDynamicSpeed(em, player.PlatformId, player.CharacterEntity, moveBonusPct);

        PlayerLastCombatTimes.TryGetValue(player.PlatformId, out double lastPlayerCombat);
        if (oocHealPerSec > 0.1f && now - lastPlayerCombat >= 5.5)
            HealEntityClamped(em, player.CharacterEntity, oocHealPerSec * dt);

        if (sunDecayPct > 0.01f && Bridge.TryRead<TakeDamageInSun>(em, player.CharacterEntity, out var pSun) && pSun.ChargeValue > 0.05f)
        {
            pSun.ChargeValue = MathF.Max(0f, pSun.ChargeValue - dt * sunDecayPct * 0.85f);
            Bridge.TryWrite(em, player.CharacterEntity, in pSun);
        }

        if (bloodSavePct > 0.01f && Bridge.TryRead<Blood>(em, player.CharacterEntity, out var blood) && blood.Value > 1f && blood.Value < blood.MaxBlood._Value)
        {
            blood.Value = MathF.Min(blood.MaxBlood._Value, blood.Value + dt * 0.018f * bloodSavePct);
            Bridge.TryWrite(em, player.CharacterEntity, in blood);
        }
    }

    public static void ApplyPlayerDynamicSpeed(EntityManager em, ulong platformId, Entity charEntity, float bonusPct)
    {
        if (Bridge.TryRead<Mounter>(em, charEntity, out var mounter) && mounter.MountEntity != Entity.Null)
        {
            ClearPlayerDynamicSpeed(em, platformId, charEntity);
            return;
        }

        if (!Bridge.TryRead<Movement>(em, charEntity, out var mov))
            return;

        float prevApplied = 0f;
        if (PlayerSpeedDeltas.TryGetValue(platformId, out var prev) && prev.CharEntity == charEntity)
            prevApplied = prev.AppliedSpeedDelta;

        float cleanBase = MathF.Max(3.5f, mov.Speed._Value - prevApplied);
        float desiredDelta = bonusPct > 0.005f ? MathF.Round(cleanBase * Math.Min(0.28f, bonusPct), 3) : 0f;

        if (MathF.Abs(desiredDelta - prevApplied) > 0.01f)
        {
            mov.Speed._Value = cleanBase + desiredDelta;
            Bridge.TryWrite(em, charEntity, in mov);
            PlayerSpeedDeltas[platformId] = (charEntity, desiredDelta);
        }
    }

    public static void ClearPlayerDynamicSpeed(EntityManager em, ulong platformId, Entity charEntity)
    {
        if (!PlayerSpeedDeltas.TryRemove(platformId, out var prev))
            return;

        Entity target = Bridge.Exists(em, prev.CharEntity) ? prev.CharEntity : charEntity;
        if (MathF.Abs(prev.AppliedSpeedDelta) > 0.005f && Bridge.TryRead<Movement>(em, target, out var mov))
        {
            mov.Speed._Value = MathF.Max(3.5f, mov.Speed._Value - prev.AppliedSpeedDelta);
            Bridge.TryWrite(em, target, in mov);
        }
    }

    // HELPERS
    private static void HealEntityClamped(EntityManager em, Entity entity, float amount)
    {
        if (amount <= 0.05f || !Bridge.TryRead<Health>(em, entity, out var hp) || hp.IsDead)
            return;

        float max = hp.MaxHealth._Value;
        if (hp.Value >= max - 0.05f)
            return;

        hp.Value = MathF.Min(max, hp.Value + amount);
        Bridge.TryWrite(em, entity, in hp);
    }

    private static void ShortenGroupCooldown(EntityManager em, World world, Entity groupEntity, float fraction)
    {
        if (!Bridge.TryRead<AbilityCooldownState>(em, groupEntity, out var cd))
            return;

        double now = Bridge.GetServerTime(world);
        float rem = (float)(cd.CooldownEndTime - now);
        if (rem <= 0.4f)
            return;

        float shortened = MathF.Max(0.35f, rem * (1.0f - fraction));
        cd.CooldownEndTime = now + shortened;
        cd.CurrentCooldown = shortened;
        Bridge.TryWrite(em, groupEntity, in cd);
    }

    private static void TriggerStormBounce(EntityManager em, Entity playerChar, Entity spiritEnt, Entity hitTarget, float shockDamage)
    {
        var serverWorld = Bridge.GetServerWorld();
        if (serverWorld == null || !Bridge.TryReadPosition(em, hitTarget, out float3 origin) || !Bridge.TryRead<Team>(em, playerChar, out var pTeam))
            return;

        var q = Guardian.GetUnitQuery(em, serverWorld);
        if (q.IsEmptyIgnoreFilter)
            return;

        var arr = q.ToEntityArray(Allocator.Temp);
        var translations = q.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int len = Math.Min(arr.Length, translations.Length);
            for (int i = 0; i < len; i++)
            {
                float3 pos = translations[i].Value;
                if (math.distancesq(origin.xz, pos.xz) > 6.5f * 6.5f)
                    continue;

                Entity e = arr[i];
                if (e == hitTarget || !Guardian.IsValidHostileTarget(em, e, playerChar, spiritEnt, pTeam))
                    continue;

                if (Bridge.TryRead<Health>(em, e, out var hp) && hp.Value > shockDamage + 2f)
                {
                    hp.Value -= shockDamage;
                    Bridge.TryWrite(em, e, in hp);
                    break;
                }
            }
        }
        finally
        {
            if (arr.IsCreated)
                arr.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }
    }

    private static void ApplyBriefChill(EntityManager em, World world, Entity enemy)
    {
        long key = Summoner.PackEntity(enemy);
        double now = Bridge.GetServerTime(world);
        if (ChilledEnemies.ContainsKey(key))
            return;

        if (Bridge.TryRead<Movement>(em, enemy, out var mov) && mov.Speed._Value > 1.5f)
        {
            float orig = mov.Speed._Value;
            mov.Speed._Value = orig * 0.72f;
            Bridge.TryWrite(em, enemy, in mov);
            ChilledEnemies[key] = (orig, now + 2.5);
        }
    }

    private static void TickExpiredChills(EntityManager em, double now)
    {
        if (ChilledEnemies.IsEmpty)
            return;

        foreach (var kv in ChilledEnemies)
        {
            if (now < kv.Value.ExpireTime)
                continue;

            if (ChilledEnemies.TryRemove(kv.Key, out var info))
            {
                Entity e = new Entity { Index = (int)(kv.Key >> 32), Version = (int)(uint)kv.Key };
                if (Bridge.TryRead<Movement>(em, e, out var mov))
                {
                    mov.Speed._Value = info.OriginalSpeed;
                    Bridge.TryWrite(em, e, in mov);
                }
            }
        }
    }

    private static void TryGrantNodeYieldSample(EntityManager em, World world, in PlayerActor player, Entity nodeEntity, int minQty, int maxQty)
    {
        try
        {
            if (!Bridge.Has<YieldResourcesOnDamageTaken>(em, nodeEntity))
                return;

            var buf = em.GetBuffer<YieldResourcesOnDamageTaken>(nodeEntity);
            if (buf.Length == 0)
                return;

            PrefabGUID itemGuid = buf[0].ItemType;
            int qty;
            lock (Rng)
            {
                qty = Rng.Next(minQty, maxQty + 1);
            }

            TryAddItemToPlayer(em, world, player.CharacterEntity, itemGuid, qty);
        }
        catch
        {
        }
    }

    public static bool TryFindItemGuidByName(World world, string prefabName, out PrefabGUID guid)
    {
        guid = default;
        try
        {
            var pSys = world.GetExistingSystemManaged(Il2CppInterop.Runtime.Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();
            if (pSys != null && pSys._PrefabLookupMap.IsCreated)
                return pSys._PrefabLookupMap.TryGetPrefabGuidWithName(prefabName, out guid, true);
        }
        catch
        {
        }

        return false;
    }

    public static void TryAddItemToPlayer(EntityManager em, World world, Entity playerChar, PrefabGUID itemGuid, int amount)
    {
        if (itemGuid._Value == 0 || amount <= 0)
            return;

        try
        {
            var gds = Bridge.GetGameDataSystem(world);
            if (gds == null || !gds.ItemHashLookupMap.IsCreated || !gds.ItemHashLookupMap.ContainsKey(itemGuid))
                return;

            var settings = AddItemSettings.Create(em, gds.ItemHashLookupMap, false, default, default, false, false, true, default);
            InventoryUtilitiesServer.TryAddItem(settings, playerChar, itemGuid, amount);
        }
        catch
        {
        }
    }

    private static bool IsLikelySpellSource(EntityManager em, World world, Entity src)
    {
        string sName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, src), world).ToUpperInvariant();
        if (string.IsNullOrEmpty(sName))
            return false;

        return sName.Contains("BLOOD") || sName.Contains("CHAOS") || sName.Contains("FROST") ||
               sName.Contains("STORM") || sName.Contains("UNHOLY") || sName.Contains("ILLUSION") ||
               sName.Contains("PROJECTILE") || sName.Contains("NOVA");
    }

    private static bool RollPercent(float pct)
    {
        if (pct <= 0f)
            return false;

        lock (Rng)
        {
            return Rng.NextDouble() * 100.0 < pct;
        }
    }

    public static void Reset()
    {
        PlayerSpeedDeltas.Clear();
        PlayerLastCombatTimes.Clear();
        ChilledEnemies.Clear();
    }
}
