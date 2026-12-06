using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Tuning;

namespace AdvancedFollowers.Roster;

// BLESSING_IDS
public enum BlessingKind
{
    MinerBounty = 0,
    LumberjackEdge = 1,
    HerbalistEssence = 2,
    TreasureSense = 3,
    WarriorWrath = 4,
    SorcererFocus = 5,
    WindStep = 6,
    BloodSiphon = 7,
    ExecutionerCrit = 8,
    IronAegis = 9,
    ChronoSpell = 10,
    BladeTempo = 11,
    TitanHeart = 12,
    VBloodSlayer = 13,
    UndeadBane = 14,
    BeastTamer = 15,
    ShadowStalker = 16,
    FlameWard = 17,
    SilverImmunity = 18,
    SunShroud = 19,
    NobleVein = 20,
    StormChain = 21,
    FrostTouch = 22,
    SoulLink = 23
}

public sealed class BlessingDefinition
{
    public BlessingKind Kind { get; init; }
    public string Title { get; init; } = string.Empty;
    public float BasePrimaryValue { get; init; }
    public float BaseSecondaryValue { get; init; }
    public string SummaryTemplate { get; init; } = string.Empty;
    public SpiritArchetype PreferredArchetype { get; init; }
}

public sealed class SynergySummaryState
{
    public bool HasNobleBlood { get; set; }
    public bool HasPackInstinct { get; set; }
    public bool HasUndyingWatch { get; set; }
    public bool HasBattleTactics { get; set; }
    public bool HasAncientHarmony { get; set; }
    public bool HasFullCircle { get; set; }
    public List<HudSynergyView> ActiveViews { get; } = new();
}

public static class Blessings
{
    static Blessings() { }

    // DEFINITIONS_24
    private static readonly BlessingDefinition[] Definitions =
    {
        new() { Kind = BlessingKind.MinerBounty, Title = global::AdvancedFollowers.Locale.Get("Madenci Bereketi"), BasePrimaryValue = 25f, BaseSecondaryValue = 12f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Maden vuruşlarında %{0} ihtimalle ekstra cevher ve +%{1} maden hasarı"), PreferredArchetype = SpiritArchetype.Mechanical },
        new() { Kind = BlessingKind.LumberjackEdge, Title = global::AdvancedFollowers.Locale.Get("Oduncu Keskinliği"), BasePrimaryValue = 25f, BaseSecondaryValue = 12f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Ağaç vuruşlarında %{0} ihtimalle ekstra odun ve +%{1} kesim hasarı"), PreferredArchetype = SpiritArchetype.Beast },
        new() { Kind = BlessingKind.HerbalistEssence, Title = global::AdvancedFollowers.Locale.Get("Bahçıvan Özü"), BasePrimaryValue = 28f, BaseSecondaryValue = 3f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Bitki hasadında %{0} ihtimalle +{1} ekstra bitki ve lif"), PreferredArchetype = SpiritArchetype.Beast },
        new() { Kind = BlessingKind.TreasureSense, Title = global::AdvancedFollowers.Locale.Get("Ganimet Sezgisi"), BasePrimaryValue = 18f, BaseSecondaryValue = 8f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Öldürülen düşmanlardan %{0} ihtimalle +{1} kan özü veya para"), PreferredArchetype = SpiritArchetype.Human },
        new() { Kind = BlessingKind.WarriorWrath, Title = global::AdvancedFollowers.Locale.Get("Savaşçı Gazabı"), BasePrimaryValue = 10f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun fiziksel saldırılarına +%{0} ek hasar"), PreferredArchetype = SpiritArchetype.Human },
        new() { Kind = BlessingKind.SorcererFocus, Title = global::AdvancedFollowers.Locale.Get("Büyücü Odaklanması"), BasePrimaryValue = 12f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun tüm büyülerine +%{0} ek büyü hasarı"), PreferredArchetype = SpiritArchetype.Undead },
        new() { Kind = BlessingKind.WindStep, Title = global::AdvancedFollowers.Locale.Get("Rüzgar Adımı"), BasePrimaryValue = 8f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncuya +%{0} ekstra hareket hızı kazandırır"), PreferredArchetype = SpiritArchetype.Beast },
        new() { Kind = BlessingKind.BloodSiphon, Title = global::AdvancedFollowers.Locale.Get("Vampirik Sömürü"), BasePrimaryValue = 6f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncu vuruşlarında verilen hasarın %{0} kadarı can yeniler"), PreferredArchetype = SpiritArchetype.VBlood },
        new() { Kind = BlessingKind.ExecutionerCrit, Title = global::AdvancedFollowers.Locale.Get("Cellat İçgüdüsü"), BasePrimaryValue = 12f, BaseSecondaryValue = 35f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Saldırılarda %{0} ihtimalle +%{1} yıkıcı kritik hasar"), PreferredArchetype = SpiritArchetype.Human },
        new() { Kind = BlessingKind.IronAegis, Title = global::AdvancedFollowers.Locale.Get("Demir Siper"), BasePrimaryValue = 10f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun aldığı tüm hasarı %{0} azaltır"), PreferredArchetype = SpiritArchetype.Mechanical },
        new() { Kind = BlessingKind.ChronoSpell, Title = global::AdvancedFollowers.Locale.Get("Zaman Bükücü"), BasePrimaryValue = 12f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun büyü bekleme sürelerini %{0} kısaltır"), PreferredArchetype = SpiritArchetype.VBlood },
        new() { Kind = BlessingKind.BladeTempo, Title = global::AdvancedFollowers.Locale.Get("Silah Çevikliği"), BasePrimaryValue = 12f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun silah yeteneği bekleme sürelerini %{0} kısaltır"), PreferredArchetype = SpiritArchetype.Human },
        new() { Kind = BlessingKind.TitanHeart, Title = global::AdvancedFollowers.Locale.Get("Dev Yürek"), BasePrimaryValue = 4.5f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Savaş dışındayken oyuncuya saniyede +{0} can yenilemesi"), PreferredArchetype = SpiritArchetype.Beast },
        new() { Kind = BlessingKind.VBloodSlayer, Title = global::AdvancedFollowers.Locale.Get("Patron Avcısı"), BasePrimaryValue = 14f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("V-Kanı patronlarına karşı +%{0} ek hasar"), PreferredArchetype = SpiritArchetype.VBlood },
        new() { Kind = BlessingKind.UndeadBane, Title = global::AdvancedFollowers.Locale.Get("Işık Muhafızı"), BasePrimaryValue = 16f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("İskelet ve hortlaklara karşı +%{0} ek hasar"), PreferredArchetype = SpiritArchetype.Undead },
        new() { Kind = BlessingKind.BeastTamer, Title = global::AdvancedFollowers.Locale.Get("Yırtıcı Terbiyecisi"), BasePrimaryValue = 16f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Yaratık ve vahşi hayvanlara karşı +%{0} ek hasar"), PreferredArchetype = SpiritArchetype.Beast },
        new() { Kind = BlessingKind.ShadowStalker, Title = global::AdvancedFollowers.Locale.Get("Gölge Suikastçısı"), BasePrimaryValue = 16f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("İnsan ve milis birliklerine karşı +%{0} ek hasar"), PreferredArchetype = SpiritArchetype.Human },
        new() { Kind = BlessingKind.FlameWard, Title = global::AdvancedFollowers.Locale.Get("Alev Kalkanı"), BasePrimaryValue = 25f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Ateş ve yanma kaynaklı hasarı %{0} azaltır"), PreferredArchetype = SpiritArchetype.Demon },
        new() { Kind = BlessingKind.SilverImmunity, Title = global::AdvancedFollowers.Locale.Get("Gümüş Perdesi"), BasePrimaryValue = 35f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Gümüş zehirlenmesi ve gümüş hasarını %{0} azaltır"), PreferredArchetype = SpiritArchetype.Mechanical },
        new() { Kind = BlessingKind.SunShroud, Title = global::AdvancedFollowers.Locale.Get("Güneş Örtüsü"), BasePrimaryValue = 30f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Güneş ışığı yanma birikimini %{0} yavaşlatır"), PreferredArchetype = SpiritArchetype.Undead },
        new() { Kind = BlessingKind.NobleVein, Title = global::AdvancedFollowers.Locale.Get("Asil Damar"), BasePrimaryValue = 25f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Kan havuzunun zamanla tükenmesini %{0} yavaşlatır"), PreferredArchetype = SpiritArchetype.VBlood },
        new() { Kind = BlessingKind.StormChain, Title = global::AdvancedFollowers.Locale.Get("Fırtına Zinciri"), BasePrimaryValue = 16f, BaseSecondaryValue = 14f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Vuruşlarda %{0} ihtimalle yakındaki düşmana +{1} şok hasarı sıçratır"), PreferredArchetype = SpiritArchetype.Mechanical },
        new() { Kind = BlessingKind.FrostTouch, Title = global::AdvancedFollowers.Locale.Get("Buzul Dokunuşu"), BasePrimaryValue = 18f, BaseSecondaryValue = 10f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Vuruşlarda %{0} ihtimalle +{1} ayaz hasarı vurur ve yavaşlatır"), PreferredArchetype = SpiritArchetype.Undead },
        new() { Kind = BlessingKind.SoulLink, Title = global::AdvancedFollowers.Locale.Get("Ruh Bağlantısı"), BasePrimaryValue = 15f, BaseSecondaryValue = 0f, SummaryTemplate = global::AdvancedFollowers.Locale.Get("Oyuncunun aldığı hasarın %{0} kadarını aktif ruha devreder"), PreferredArchetype = SpiritArchetype.Demon }
    };

    public static int Count => Definitions.Length;

    public static BlessingDefinition GetDefinition(int id)
    {
        int idx = Math.Clamp(id, 0, Definitions.Length - 1);
        return Definitions[idx];
    }

    // ROLLING_BLESSINGS
    public static List<int> RollBlessingsForSpirit(SpiritArchetype archetype, bool isShiny, Random rng)
    {
        int targetCount = isShiny ? 2 : 1;
        var chosen = new List<int>(targetCount);

        while (chosen.Count < targetCount)
        {
            int candidate;
            if (chosen.Count == 0 && rng.NextDouble() < 0.45)
            {
                var themed = new List<int>(8);
                for (int i = 0; i < Definitions.Length; i++)
                {
                    if (Definitions[i].PreferredArchetype == archetype)
                        themed.Add(i);
                }

                candidate = themed.Count > 0 ? themed[rng.Next(themed.Count)] : rng.Next(Definitions.Length);
            }
            else
            {
                candidate = rng.Next(Definitions.Length);
            }

            if (!chosen.Contains(candidate))
                chosen.Add(candidate);
        }

        return chosen;
    }

    // SCALED_VALUES
    public static (float Primary, float Secondary) GetScaledValues(int blessingId, int spiritLevel, int prestigeStars)
    {
        var def = GetDefinition(blessingId);
        float mult = Formulas.GetPlayerBlessingPotencyFactor(spiritLevel, prestigeStars);
        float p = MathF.Round(Math.Min(def.BasePrimaryValue * mult, def.BasePrimaryValue * 2.4f), 1);
        float s = MathF.Round(Math.Min(def.BaseSecondaryValue * mult, def.BaseSecondaryValue * 2.4f), 1);
        return (p, s);
    }

    public static HudBlessingView FormatBlessingView(int blessingId, int spiritLevel, int prestigeStars)
    {
        var def = GetDefinition(blessingId);
        var (p, s) = GetScaledValues(blessingId, spiritLevel, prestigeStars);
        string pStr = p.ToString("0.#", Phrases.Turkish);
        string sStr = Math.Max(1f, MathF.Round(s)).ToString("0", Phrases.Turkish);
        return new HudBlessingView
        {
            Id = blessingId,
            Title = def.Title,
            Summary = string.Format(Phrases.Turkish, def.SummaryTemplate, pStr, sStr)
        };
    }

    public static string JoinBlessingTitles(List<int> ids)
    {
        if (ids.Count == 0)
            return Definitions[0].Title;

        if (ids.Count == 1)
            return GetDefinition(ids[0]).Title;

        return $"{GetDefinition(ids[0]).Title} + {GetDefinition(ids[1]).Title}";
    }

    // POOL_SYNERGIES
    public static SynergySummaryState EvaluateSynergies(IReadOnlyList<SpiritRecord> pool, int maxPoolSize)
    {
        var state = new SynergySummaryState();
        int vBloods = 0, beasts = 0, undeads = 0, humans = 0, shinies = 0;

        for (int i = 0; i < pool.Count; i++)
        {
            var s = pool[i];
            if (s.IsVBlood || s.Archetype == SpiritArchetype.VBlood) vBloods++;
            if (s.Archetype == SpiritArchetype.Beast) beasts++;
            if (s.Archetype == SpiritArchetype.Undead) undeads++;
            if (s.Archetype == SpiritArchetype.Human) humans++;
            if (s.IsShiny) shinies++;
        }

        if (vBloods >= 2)
        {
            state.HasNobleBlood = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Asil Kan Meclisi (2+ V-Kanı)"),
                Summary = global::AdvancedFollowers.Locale.Get("Oyuncuya +%6 Fiziksel ve Büyü Hasarı")
            });
        }

        if (beasts >= 2)
        {
            state.HasPackInstinct = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Sürü İçgüdüsü (2+ Yaratık)"),
                Summary = global::AdvancedFollowers.Locale.Get("Oyuncuya +%5 Hareket Hızı ve +%15 Kaynak İhtimali")
            });
        }

        if (undeads >= 2)
        {
            state.HasUndyingWatch = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Ölümsüz Nöbet (2+ Hortlak)"),
                Summary = global::AdvancedFollowers.Locale.Get("Ölen ruhların dirilme süresi 15 sn kısalır ve +%3 Can Çalma")
            });
        }

        if (humans >= 2)
        {
            state.HasBattleTactics = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Savaş Taktiği (2+ İnsan)"),
                Summary = global::AdvancedFollowers.Locale.Get("Oyuncuya +%8 Kritik Hasar ve +%5 Yetenek Hızı")
            });
        }

        if (shinies >= 2)
        {
            state.HasAncientHarmony = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Kadim Uyum (2+ Kadim Ruh)"),
                Summary = global::AdvancedFollowers.Locale.Get("Aktif ruhun kazandığı tüm deneyim +%20 artar")
            });
        }

        if (pool.Count >= Math.Max(2, maxPoolSize))
        {
            state.HasFullCircle = true;
            state.ActiveViews.Add(new HudSynergyView
            {
                Name = global::AdvancedFollowers.Locale.Get("Tam Ruh Çemberi (5/5 Dolu Havuz)"),
                Summary = global::AdvancedFollowers.Locale.Get("Aktif ruhun tüm savaş nitelikleri +%10 güçlenir")
            });
        }

        return state;
    }
}
