using System;
using System.Collections.Generic;
using AdvancedLevelHUD.Snapshots;
using Il2CppInterop.Runtime;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace AdvancedLevelHUD.Presentation;

public static class Icons
{
    // ICON_CACHES
    private static readonly Dictionary<string, Sprite> BranchSprites = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, int> BranchScores = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<BranchGroup, Sprite> FallbackEmblems = new();
    private static readonly List<Texture2D> GeneratedTextures = new();
    private static World? _scannedWorld;
    private static bool _scanCompletedForWorld;
    private static float _nextRetryRealtime;

    // PUBLIC_LOOKUP
    public static Sprite GetBranchIcon(World? clientWorld, string branchKey, BranchGroup group)
    {
        WarmUpIfNeeded(clientWorld);

        if (BranchSprites.TryGetValue(branchKey, out var real) && Sprites.IsUnityObjectAlive(real))
            return real;

        return GetOrCreateFallbackEmblem(group);
    }

    public static void WarmUpIfNeeded(World? clientWorld)
    {
        if (clientWorld is not { IsCreated: true })
            return;

        if (_scannedWorld == clientWorld && _scanCompletedForWorld)
            return;

        float now = Time.realtimeSinceStartup;
        if (_scannedWorld == clientWorld && now < _nextRetryRealtime)
            return;

        _nextRetryRealtime = now + 4.0f;

        try
        {
            var ps = clientWorld.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();
            var gds = clientWorld.GetExistingSystemManaged(Il2CppType.Of<GameDataSystem>())?.TryCast<GameDataSystem>();
            if (ps == null || gds == null || !ps._PrefabLookupMap.IsCreated || !ps._PrefabLookupMap.GuidToEntityMap.IsCreated)
                return;

            int mapCount = ps._PrefabLookupMap.GuidToEntityMap.Count();
            if (mapCount < 100)
                return;

            _scannedWorld = clientWorld;
            if (mapCount >= 2000)
                _scanCompletedForWorld = true;
            var reg = gds.ManagedDataRegistry;
            var em = clientWorld.EntityManager;
            var eqType = new ComponentType(Il2CppType.Of<EquippableData>(), ComponentType.AccessMode.ReadOnly);

            var kv = ps._PrefabLookupMap.GuidToEntityMap.GetKeyValueArrays(Allocator.Temp);
            try
            {
                int len = kv.Length;
                for (int i = 0; i < len; i++)
                {
                    PrefabGUID guid = kv.Keys[i];
                    Entity entity = kv.Values[i];
                    if (guid._Value == 0)
                        continue;

                    string pName = ps._PrefabLookupMap.GetName(guid) ?? string.Empty;

                    var mItem = reg.GetOrDefaultWithoutLogging<ManagedItemData>(guid);
                    if (mItem != null && !mItem.WasCollected && mItem.Pointer != IntPtr.Zero && Sprites.IsUnityObjectAlive(mItem.Icon))
                    {
                        var icon = mItem.Icon!;
                        string token = (pName + " " + icon.name).ToUpperInvariant();
                        if (!IsRejectedToken(token))
                        {
                            if (em.Exists(entity) && em.HasComponent(entity, eqType))
                            {
                                var eq = em.GetComponentData<EquippableData>(entity);
                                string? wKey = MapWeaponType(eq.WeaponType);
                                if (wKey != null)
                                    TryAssignCandidate(wKey, icon, ScoreWeaponToken(token));
                            }

                            ScoreNonWeaponItem(token, icon);
                        }
                        continue;
                    }

                    var mAb = reg.GetOrDefaultWithoutLogging<ManagedAbilityGroupData>(guid);
                    if (mAb != null && !mAb.WasCollected && mAb.Pointer != IntPtr.Zero && Sprites.IsUnityObjectAlive(mAb.Icon))
                    {
                        var icon = mAb.Icon!;
                        string token = (pName + " " + icon.name).ToUpperInvariant();
                        if (!IsRejectedToken(token))
                            ScoreAbilityIcon(token, icon);
                        continue;
                    }

                    var mSchool = reg.GetOrDefaultWithoutLogging<ManagedSpellSchoolData>(guid);
                    if (mSchool != null && !mSchool.WasCollected && mSchool.Pointer != IntPtr.Zero && Sprites.IsUnityObjectAlive(mSchool.UIIcon))
                        AssignSpellSchoolIcon(mSchool);
                }
            }
            finally
            {
                if (kv.Keys.IsCreated)
                    kv.Dispose();
            }
        }
        catch
        {
        }
    }

    // SPELL_SCHOOL_SCAN
    private static void AssignSpellSchoolIcon(ManagedSpellSchoolData s)
    {
        string? key = s.AbilitySchool switch
        {
            AbilitySchoolType.Blood => "BloodMagic",
            AbilitySchoolType.Unholy => "UnholyMagic",
            AbilitySchoolType.Illusion => "IllusionMagic",
            AbilitySchoolType.Frost => "FrostMagic",
            AbilitySchoolType.Chaos => "ChaosMagic",
            AbilitySchoolType.Storm => "StormMagic",
            _ => null
        };

        if (key != null && Sprites.IsUnityObjectAlive(s.UIIcon))
            TryAssignCandidate(key, s.UIIcon!, 100);
    }

    // SCORING_RULES
    private static bool IsRejectedToken(string token)
    {
        return token.Contains("SHATTERED") || token.Contains("BROKEN") || token.Contains("DEBUG") ||
               token.Contains("TEMPLATE") || token.Contains("EMPTY");
    }

    private static string? MapWeaponType(WeaponType wt) => wt switch
    {
        WeaponType.Sword => "Sword",
        WeaponType.Axes => "Axes",
        WeaponType.Mace => "Mace",
        WeaponType.Spear => "Spear",
        WeaponType.Scythe => "Reaper",
        WeaponType.Slashers => "Slashers",
        WeaponType.Crossbow => "Crossbow",
        WeaponType.Pistols => "Pistols",
        WeaponType.GreatSword => "Greatsword",
        WeaponType.Longbow => "Longbow",
        WeaponType.Whip => "Whip",
        WeaponType.Daggers => "Daggers",
        WeaponType.Claws => "Claws",
        WeaponType.Twinblades => "Twinblades",
        WeaponType.FishingPole => "Fishing",
        _ => null
    };

    private static int ScoreWeaponToken(string token)
    {
        int s = 20;
        if (token.Contains("SANGUINE")) s = 90;
        else if (token.Contains("DARKSILVER")) s = 80;
        else if (token.Contains("IRON")) s = 70;
        else if (token.Contains("COPPER")) s = 55;
        if (token.Contains("UNIQUE") || token.Contains("ANCESTRAL")) s -= 12;
        return s;
    }

    private static void ScoreNonWeaponItem(string token, Sprite icon)
    {
        if (token.Contains("INGREDIENT_WOOD") || token.endswith_or_contains("_WOOD"))
            TryAssignCandidate("Lumberjack", icon, token.Contains("ITEM_INGREDIENT_WOOD") ? 95 : 55);
        if (token.Contains("IRONORE") || token.Contains("COPPERORE"))
            TryAssignCandidate("Miner", icon, token.Contains("IRONORE") ? 92 : 82);
        if (token.Contains("BLOODROSE") || token.Contains("MOURNINGLILY"))
            TryAssignCandidate("Gardener", icon, token.Contains("BLOODROSE") ? 94 : 80);
        if (token.Contains("STONEBRICK"))
            TryAssignCandidate("Construction", icon, 92);
        if (token.Contains("REINFORCEDPLANK"))
            TryAssignCandidate("Workbench", icon, 92);
        if (token.Contains("INGREDIENT_PLANK") && !token.Contains("REINFORCED"))
            TryAssignCandidate("Sawmill", icon, 94);
        if (token.Contains("GRAVEDUST") || token.Contains("STONEDUST"))
            TryAssignCandidate("Grinder", icon, token.Contains("GRAVEDUST") ? 90 : 82);
        if (token.Contains("COPPERINGOT") || token.Contains("IRONINGOT"))
            TryAssignCandidate("Furnace", icon, token.Contains("IRONINGOT") ? 92 : 86);
        if (token.Contains("WHETSTONE"))
            TryAssignCandidate("Anvil", icon, 94);
        if (token.Contains("RADIUMALLOY") || token.Contains("ONYXTEAR"))
            TryAssignCandidate("AncestralForge", icon, token.Contains("ONYXTEAR") ? 94 : 88);
        if (token.Contains("ENCHANTEDBREW") || token.Contains("POTION") || token.Contains("GLASSBOTTLE"))
            TryAssignCandidate("AlchemyTable", icon, token.Contains("BREW") ? 90 : 72);
        if (token.Contains("GEM_RUBY") || token.Contains("GEM_SAPPHIRE"))
            TryAssignCandidate("GemCutting", icon, token.Contains("T03") || token.Contains("FLAWLESS") ? 95 : 82);
        if (token.Contains("INGREDIENT_CLOTH") || token.Contains("SILK"))
            TryAssignCandidate("TailoringBench", icon, token.Contains("SILK") ? 90 : 86);
        if (token.Contains("SADDLE"))
            TryAssignCandidate("Cavalry", icon, 92);
    }

    private static bool endswith_or_contains(this string token, string suffix)
        => token.EndsWith(suffix, StringComparison.Ordinal) || token.Contains(suffix + "_", StringComparison.Ordinal);

    private static void ScoreAbilityIcon(string token, Sprite icon)
    {
        if (token.Contains("UNARMED") && token.Contains("PRIMARY"))
            TryAssignCandidate("Unarmed", icon, 95);
        else if (token.Contains("UNARMED"))
            TryAssignCandidate("Unarmed", icon, 70);

        if (token.Contains("SHAPESHIFT_WOLF") || token.Contains("FORM_WOLF"))
            TryAssignCandidate("WolfForm", icon, token.Contains("SHAPESHIFT") ? 96 : 82);
        if (token.Contains("SHAPESHIFT_BEAR") || token.Contains("FORM_BEAR"))
            TryAssignCandidate("BearForm", icon, token.Contains("SHAPESHIFT") ? 96 : 82);
        if (token.Contains("SHAPESHIFT_RAT") || token.Contains("FORM_RAT"))
            TryAssignCandidate("RatForm", icon, token.Contains("SHAPESHIFT") ? 96 : 82);
        if (token.Contains("SHAPESHIFT_BAT") || token.Contains("FORM_BAT"))
            TryAssignCandidate("BatForm", icon, token.Contains("SHAPESHIFT") ? 96 : 82);
        if (token.Contains("MOUNT_HORSE") || token.Contains("SUMMON_HORSE") || token.Contains("GALLOP"))
            TryAssignCandidate("Cavalry", icon, 78);

        if (token.Contains("BLOOD_SHADOWBOLT") || token.Contains("BLOODRITE"))
            TryAssignCandidate("BloodMagic", icon, 75);
        if (token.Contains("UNHOLY_CORRUPTEDSKULL") || token.Contains("WARD_OF_THE_DAMNED"))
            TryAssignCandidate("UnholyMagic", icon, 75);
        if (token.Contains("ILLUSION_SPECTRALSWORD") || token.Contains("WOLF_SPIRIT"))
            TryAssignCandidate("IllusionMagic", icon, 75);
        if (token.Contains("FROST_ICE_NOVA") || token.Contains("FROSTBAT"))
            TryAssignCandidate("FrostMagic", icon, 75);
        if (token.Contains("CHAOS_VOLLEY") || token.Contains("AFTERSHOCK"))
            TryAssignCandidate("ChaosMagic", icon, 75);
        if (token.Contains("STORM_BALL_LIGHTNING") || token.Contains("CYCLONE"))
            TryAssignCandidate("StormMagic", icon, 75);
    }

    private static void TryAssignCandidate(string branchKey, Sprite icon, int score)
    {
        if (!BranchScores.TryGetValue(branchKey, out int prev) || score > prev || !Sprites.IsUnityObjectAlive(BranchSprites[branchKey]))
        {
            BranchScores[branchKey] = score;
            BranchSprites[branchKey] = icon;
        }
    }

    // PROCEDURAL_FALLBACK_EMBLEMS
    private static Sprite GetOrCreateFallbackEmblem(BranchGroup group)
    {
        if (FallbackEmblems.TryGetValue(group, out var s) && Sprites.IsUnityObjectAlive(s))
            return s;

        const int size = 36;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };

        float c = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float nx = (x - c) / c;
                float ny = (y - c) / c;
                float a = SampleGlyphAlpha(group, nx, ny);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        }

        tex.Apply(false, false);
        GeneratedTextures.Add(tex);
        var spr = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        spr.hideFlags = HideFlags.HideAndDontSave;
        FallbackEmblems[group] = spr;
        return spr;
    }

    private static float SampleGlyphAlpha(BranchGroup group, float nx, float ny)
    {
        float ax = Mathf.Abs(nx), ay = Mathf.Abs(ny);
        return group switch
        {
            BranchGroup.Weapon => Mathf.Clamp01((0.14f - Mathf.Abs(nx - ny)) * 7f) * (ax < 0.72f && ay < 0.72f ? 1f : 0f)
                                + Mathf.Clamp01((0.14f - Mathf.Abs(nx + ny)) * 7f) * (ax < 0.72f && ay < 0.72f ? 1f : 0f),
            BranchGroup.Spell => Mathf.Clamp01((0.76f - (ax + ay)) * 5f) * Mathf.Clamp01(((ax + ay) - 0.34f) * 6f),
            BranchGroup.Gather => Mathf.Clamp01((0.68f - Mathf.Sqrt(nx * nx * 1.4f + ny * ny)) * 5f),
            BranchGroup.Craft => (ay < 0.52f && ax < 0.62f && (ay > 0.22f || ax < 0.28f)) ? 0.9f : 0f,
            _ => Mathf.Clamp01((0.72f - (ax * 1.2f + ay * 0.85f)) * 5f)
        };
    }
}
