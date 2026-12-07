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

public sealed partial class Vault
{
    // HUD_LIVE_SNAPSHOT_WRITER
    public void WriteHudSnapshot(
        PlayerSoulProfile profile,
        float activeCurHp,
        float activeMaxHp,
        bool isBatPhased,
        string focusTargetName,
        Entity explicitPlayerChar = default)
    {
        try
        {
            NormalizeSlots(profile);
            int maxPool = Knobs.Instance?.MaxPoolSize.Value ?? 5;
            int maxSpiritLv = Formulas.GetMaxSpiritLevel();
            int prestigeMin = Formulas.GetPrestigeMinLevel();
            var syn = Blessings.EvaluateSynergies(profile.Pool, maxPool);
            var serverWorld = Bridge.GetServerWorld();

            long nowUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            float totalCastleBonus = 0f;
            for (int c = 0; c < profile.Pool.Count; c++)
            {
                if (c != profile.ActiveSlotIndex && profile.Pool[c].Duty == SpiritDutyKind.CastleWork)
                    totalCastleBonus += Duties.ComputeSpiritCastleSpeedPct(profile.Pool[c]);
            }
            totalCastleBonus = MathF.Min(45f, totalCastleBonus);

            var doc = new HudSnapshotDocument
            {
                Language = Locale.Language,
                Sequence = Interlocked.Increment(ref _hudSequence),
                UpdatedUnixMs = nowUnixMs,
                PlatformId = profile.PlatformId,
                CharacterName = profile.CharacterName,
                MaxPoolSize = maxPool,
                MaxSpiritLevel = maxSpiritLv,
                PrestigeMinLevel = prestigeMin,
                SelectedSlotIndex = profile.SelectedSlotIndex,
                ActiveSlotIndex = profile.ActiveSlotIndex,
                SummonCooldownUntilUnixMs = 0,
                AncientShards = profile.AncientShards,
                TotalCastleSpeedBonusPct = (float)Math.Round(totalCastleBonus, 1),
                Stance = profile.Stance,
                FocusTargetName = focusTargetName ?? string.Empty,
                CaptureFilter = Filters.CloneSettings(Filters.EnsureNormalized(profile)),
                Synergies = syn.ActiveViews
            };

            if (serverWorld is { IsCreated: true })
            {
                var em = serverWorld.EntityManager;
                Entity pChar = ResolvePlayerCharacterEntity(em, profile.PlatformId, explicitPlayerChar);
                if (pChar != Entity.Null)
                    doc.BagItems = Armory.ReadPlayerBagItems(em, serverWorld, pChar);
            }

            for (int i = 0; i < profile.Pool.Count; i++)
            {
                var s = profile.Pool[i];
                bool isActive = i == profile.ActiveSlotIndex;
                var view = new HudSpiritView
                {
                    SlotNumber = i + 1,
                    Id = s.Id,
                    PrefabGuid = s.PrefabGuid,
                    PrefabName = s.PrefabName,
                    DisplayName = s.DisplayName,
                    OriginalName = s.OriginalName,
                    Archetype = s.Archetype,
                    ArchetypeName = SpiritRecord.GetArchetypeLabel(s.Archetype),
                    IsVBlood = s.IsVBlood,
                    IsShiny = s.IsShiny,
                    IsLocked = s.IsLocked,
                    IsActive = isActive,
                    IsPhasedBat = isActive && isBatPhased,
                    Level = Math.Clamp(s.Level, 1, maxSpiritLv),
                    CurrentXp = s.Level >= maxSpiritLv ? 0.0 : Math.Round(s.CurrentXp, 1),
                    RequiredXp = s.Level >= maxSpiritLv ? 0.0 : Formulas.CalculateRequiredXp(s.Level),
                    TotalEarnedXp = Math.Round(s.TotalEarnedXp, 1),
                    FusionGrantPreviewXp = Formulas.CalculateFusionTransferXp(s.TotalEarnedXp, s.Level),
                    PrestigeStars = s.PrestigeStars,
                    CurrentHp = isActive ? MathF.Round(activeCurHp, 1) : 0f,
                    MaxHp = isActive ? MathF.Round(activeMaxHp, 1) : 0f,
                    ReviveAvailableUnixMs = s.ReviveAvailableUnixMs,
                    AttackBonus = s.AttackBonus,
                    CritBonus = s.CritBonus,
                    SpeedBonus = s.SpeedBonus,
                    LeechBonus = s.LeechBonus,
                    HealthBonus = s.HealthBonus,
                    Duty = isActive ? SpiritDutyKind.None : s.Duty,
                    DutyLabel = Duties.GetDutyLabel(isActive ? SpiritDutyKind.None : s.Duty),
                    DutyShortTag = Duties.GetDutyShortTag(isActive ? SpiritDutyKind.None : s.Duty),
                    DutyProgressPct = isActive ? 0 : Duties.ComputeDutyProgressPct(s, nowUnixMs),
                    PendingDutyBags = s.PendingDutyBags,
                    CargoItems = Cargoes.BuildViews(serverWorld, s),
                    CastleSpeedBonusPct = Duties.ComputeSpiritCastleSpeedPct(s)
                };

                if (serverWorld is { IsCreated: true })
                {
                    var (gearSummary, eqViews) = Catalog.ComputeSpiritGear(serverWorld.EntityManager, serverWorld, s);
                    view.Gear = gearSummary;
                    view.Equipment = eqViews;
                }

                int gearScoreInt = (int)MathF.Round(view.Gear.TotalGearLevel);
                for (int b = 0; b < s.BlessingIds.Count; b++)
                    view.Blessings.Add(Blessings.FormatBlessingView(s.BlessingIds[b], gearScoreInt, s.PrestigeStars));

                doc.Spirits.Add(view);
            }

            _inProcessServerActive = true;
            if (_clientCachedSnapshot.PlatformId == 0 || _clientCachedSnapshot.PlatformId == doc.PlatformId)
                _clientCachedSnapshot = doc;

            Interlocked.Exchange(ref _pendingHudWrite, new PendingHudWrite
            {
                PlatformId = profile.PlatformId,
                Doc = doc
            });

            DrainPendingHudWrites();
        }
        catch
        {
        }
    }

    private static Entity ResolvePlayerCharacterEntity(EntityManager em, ulong platformId, Entity explicitChar)
    {
        if (explicitChar != Entity.Null && Bridge.Exists(em, explicitChar))
            return explicitChar;

        if (Summoner.TryGetActiveSession(platformId, out var sess) && Bridge.Exists(em, sess.OwnerCharacter))
            return sess.OwnerCharacter;

        try
        {
            var q = Bridge.CreateQuery<PlayerCharacter>(em);
            try
            {
                if (q.IsEmptyIgnoreFilter)
                    return Entity.Null;

                var arr = q.ToEntityArray(Allocator.Temp);
                try
                {
                    for (int i = 0; i < arr.Length; i++)
                    {
                        if (Bridge.TryResolvePlayer(em, arr[i], out var actor) && actor.PlatformId == platformId)
                            return arr[i];
                    }
                }
                finally
                {
                    if (arr.IsCreated)
                        arr.Dispose();
                }
            }
            finally
            {
                q.Dispose();
            }
        }
        catch
        {
        }

        return Entity.Null;
    }

    private void DrainPendingHudWrites()
    {
        if (Interlocked.CompareExchange(ref _hudWorkerBusy, 1, 0) != 0)
            return;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                while (true)
                {
                    var next = Interlocked.Exchange(ref _pendingHudWrite, null);
                    if (next == null)
                        break;

                    try
                    {
                        string payload = JsonSerializer.Serialize(next.Doc, CompactOptions);
                        WriteAtomicText(Path.Combine(_dataDir, $"hud_{next.PlatformId}.json"), payload);
                        WriteAtomicText(Path.Combine(_dataDir, "hud_latest.json"), payload);
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                Interlocked.Exchange(ref _hudWorkerBusy, 0);
            }

            if (Volatile.Read(ref _pendingHudWrite) != null)
                DrainPendingHudWrites();
        }, null);
    }

    private static void WriteAtomicText(string targetPath, string content)
    {
        string tmp = targetPath + ".tmp";
        File.WriteAllText(tmp, content, Utf8NoBom);
        File.Move(tmp, targetPath, true);
    }

    // CLIENT_POLLING
    private static DateTime _lastClientFileWriteUtc = DateTime.MinValue;
    private static string _lastClientChosenPath = string.Empty;

    public static void PollClientSnapshot(string dataDir, ulong platformId)
    {
        if (_inProcessServerActive && _clientCachedSnapshot.Sequence > 0 &&
            (platformId == 0 || _clientCachedSnapshot.PlatformId == platformId))
        {
            return;
        }

        DateTime utcNow = DateTime.UtcNow;
        if ((utcNow - _lastClientPollUtc).TotalMilliseconds < 320)
            return;

        _lastClientPollUtc = utcNow;

        if (Interlocked.CompareExchange(ref _clientPollBusy, 1, 0) != 0)
            return;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                string specific = platformId != 0 ? Path.Combine(dataDir, $"hud_{platformId}.json") : string.Empty;
                string chosen = !string.IsNullOrEmpty(specific) && File.Exists(specific)
                    ? specific
                    : Path.Combine(dataDir, "hud_latest.json");

                if (!File.Exists(chosen))
                    return;

                DateTime writeUtc = File.GetLastWriteTimeUtc(chosen);
                if (writeUtc == _lastClientFileWriteUtc && string.Equals(chosen, _lastClientChosenPath, StringComparison.OrdinalIgnoreCase))
                    return;

                using var fs = new FileStream(chosen, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs, Utf8NoBom);
                string json = sr.ReadToEnd();
                if (string.IsNullOrWhiteSpace(json))
                    return;

                var parsed = JsonSerializer.Deserialize<HudSnapshotDocument>(json, CompactOptions);
                _lastClientFileWriteUtc = writeUtc;
                _lastClientChosenPath = chosen;

                if (parsed != null &&
                    (parsed.Sequence != _clientCachedSnapshot.Sequence ||
                     parsed.UpdatedUnixMs != _clientCachedSnapshot.UpdatedUnixMs ||
                     parsed.Spirits.Count != _clientCachedSnapshot.Spirits.Count ||
                     parsed.BagItems.Count != _clientCachedSnapshot.BagItems.Count))
                {
                    Translator.Apply(parsed);
                    _clientCachedSnapshot = parsed;
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _clientPollBusy, 0);
            }
        }, null);
    }

}
