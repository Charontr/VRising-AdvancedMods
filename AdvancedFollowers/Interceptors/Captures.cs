using System;
using System.Collections.Concurrent;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

// DEATH_AND_CAPTURE_INTERCEPTOR
[HarmonyPatch(typeof(OnDeathSystem), nameof(OnDeathSystem.OnUpdate))]
public static partial class Captures
{
    public static ManualLogSource? Log { get; set; }

    private static readonly ConcurrentDictionary<long, double> ProcessedDeaths = new();
    private static readonly Random Rng = new();
    private static double _lastCleanupTime;

    [HarmonyPrefix]
    public static void Prefix(OnDeathSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            double now = Bridge.GetServerTime(world);
            CleanupOldEntries(now);

            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Bridge.TryRead<DeathEvent>(em, entities[i], out var ev) || !Bridge.Exists(em, ev.Died))
                        continue;

                    long packedDied = Summoner.PackEntity(ev.Died);
                    if (!ProcessedDeaths.TryAdd(packedDied, now))
                        continue;

                    if (Summoner.TryGetSessionBySpiritEntity(ev.Died, out var deadSpiritSession))
                    {
                        HandleActiveSpiritDeath(em, deadSpiritSession);
                        continue;
                    }

                    if (!Bridge.TryTraceRootActor(em, ev.Source, ev.Killer, out var player, out Entity responsibleSpirit))
                        continue;

                    HandleEnemyUnitKilledByPlayerOrSpirit(em, world, in player, ev.Died, responsibleSpirit);
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Captures), ex.Message));
        }
    }

    // SPIRIT_DEATH_PENALTY
    private static void HandleActiveSpiritDeath(EntityManager em, ActiveSpiritSession session)
    {
        Summoner.UnregisterDeadSpirit(em, session.SpiritEntity);
        Auras.ClearPlayerDynamicSpeed(em, session.PlatformId, session.OwnerCharacter);

        var vault = Vault.Instance;
        if (vault == null)
            return;

        var profile = vault.GetOrCreateProfile(session.PlatformId, session.CharacterName);
        int idx = -1;
        for (int i = 0; i < profile.Pool.Count; i++)
        {
            if (profile.Pool[i].Id == session.SpiritId)
            {
                idx = i;
                break;
            }
        }

        profile.ActiveSlotIndex = -1;
        if (idx < 0)
        {
            vault.WriteHudSnapshot(profile, 0f, 0f, false, string.Empty);
            return;
        }

        var spirit = profile.Pool[idx];
        double xpLoss;
        lock (Rng)
        {
            xpLoss = Formulas.RollDeathXpLoss(spirit.Level, spirit.CurrentXp, Rng);
        }

        spirit.CurrentXp = Math.Max(0.0, Math.Round(spirit.CurrentXp - xpLoss, 2));

        var syn = Blessings.EvaluateSynergies(profile.Pool, Knobs.Instance.MaxPoolSize.Value);
        int baseCd = Math.Max(5, Knobs.Instance.DeathCooldownSeconds.Value);
        int finalCd = syn.HasUndyingWatch ? Math.Max(15, baseCd - 15) : baseCd;

        spirit.ReviveAvailableUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + finalCd * 1000L;

        vault.MarkDirty();
        vault.WriteHudSnapshot(profile, 0f, 0f, false, string.Empty);

        if (Bridge.TryResolvePlayer(em, session.OwnerCharacter, out var player))
        {
            string lossLabel = xpLoss >= 0.5
                ? $"-{Math.Round(xpLoss, 0).ToString("0", Phrases.Turkish)} XP"
                : "0 XP";

            Bridge.SendChat(
                em,
                player.UserComponent,
                string.Format(
                    Phrases.Turkish,
                    Phrases.MsgSpiritDied,
                    spirit.DisplayName,
                    lossLabel,
                    finalCd));
        }
    }

}
