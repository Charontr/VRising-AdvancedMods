using System.Collections.Generic;

namespace AdvancedLevelHUD.Snapshots;

public static partial class Taxonomy
{
    // CATALOG_BUILDERS
    private static List<BranchMeta> BuildBranchList()
    {
        var list = new List<BranchMeta>(40)
        {
            new("Lumberjack", global::AdvancedLevelHUD.Locale.Get("Oduncu"), BranchGroup.Gather, 0, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda kırılan her ağaçtan kesin ek odun verir; seviye arttıkça miktar yükselir."), SkillDisplayKind.GuaranteedYield, 0.2, 0.6, 24.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Eşya"), global::AdvancedLevelHUD.Locale.Get("Ağaçlardan fazladan kereste veya güçlendirilmiş kereste düşürme şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 45.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Alan Hasadı"), global::AdvancedLevelHUD.Locale.Get("Her vuruşta kesin çalışır; menzil içindeki tüm ağaçlara aynı anda vurur."), SkillDisplayKind.AreaRadius, 0.1, 0.5, 8.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Tek Vuruş"), global::AdvancedLevelHUD.Locale.Get("Ağacı tek darbede anında devirme şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 40.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Odunculuk eylemlerinden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }),

            new("Miner", global::AdvancedLevelHUD.Locale.Get("Madenci"), BranchGroup.Gather, 1, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda kırılan her damardan kesin ek cevher ve taş verir; seviye arttıkça miktar yükselir."), SkillDisplayKind.GuaranteedYield, 0.2, 0.6, 24.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Eşya"), global::AdvancedLevelHUD.Locale.Get("Damarlardan kıymetli mücevher, kuvars veya üst cevher düşürme şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 45.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Alan Hasadı"), global::AdvancedLevelHUD.Locale.Get("Her vuruşta kesin çalışır; menzil içindeki tüm madenlere aynı anda vurur."), SkillDisplayKind.AreaRadius, 0.1, 0.5, 8.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Tek Vuruş"), global::AdvancedLevelHUD.Locale.Get("Maden damarını tek vuruşta anında parçalama şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 40.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Madencilik eylemlerinden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }),

            new("Gardener", global::AdvancedLevelHUD.Locale.Get("Bahçıvan"), BranchGroup.Gather, 2, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda biçilen her bitkiden kesin ek çiçek ve lif verir; seviye arttıkça miktar yükselir."), SkillDisplayKind.GuaranteedYield, 0.1, 0.4, 12.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Nadir Filiz"), global::AdvancedLevelHUD.Locale.Get("Bitkilerden hayalet mantarı, kutsal üzüm veya nadir ot bulma şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 45.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Alan Hasadı"), global::AdvancedLevelHUD.Locale.Get("Her vuruşta kesin çalışır; menzil içindeki tüm bitkileri aynı anda biçer."), SkillDisplayKind.AreaRadius, 0.1, 0.5, 8.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Tek Vuruş"), global::AdvancedLevelHUD.Locale.Get("Sert çalı ve mantarları tek vuruşta anında biçme şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 40.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Bahçıvanlık eylemlerinden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }),

            new("Fishing", global::AdvancedLevelHUD.Locale.Get("Balıkçılık"), BranchGroup.Gather, 3, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra Av"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda tutulan her balıkta kesin ek balık kazandırır; seviye arttıkça adet yükselir."), SkillDisplayKind.FlatFishCount, 0.1, 0.3, 6.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Nadir Hazine"), global::AdvancedLevelHUD.Locale.Get("Sudan değerli hazine, mücevher veya nadir şema çekme şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 45.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Hızlı Çekiş"), global::AdvancedLevelHUD.Locale.Get("Olta atma bekleme süresini her atışta yüzdelik olarak azaltır."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Bereketli Girdap"), global::AdvancedLevelHUD.Locale.Get("Balık noktasının av sonrasında kaybolmama şansı."), SkillDisplayKind.TriggerChance, 0.1, 0.5, 45.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Balıkçılık eylemlerinden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }),

            new("Construction", global::AdvancedLevelHUD.Locale.Get("İnşaat"), BranchGroup.Craft, 4, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Şantiye Hızı"), global::AdvancedLevelHUD.Locale.Get("Kalendeki tüm üretim, eritme ve işleme istasyonlarının çalışma hızını artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 30.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Mimari Tasarruf"), global::AdvancedLevelHUD.Locale.Get("İnşaatta harcanan malzemelerin bir kısmını şansa bağlı olmadan kesin birikimle iade eder."), SkillDisplayKind.PercentRefund, 0.1, 0.5, 25.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Bedelsiz İnşa"), global::AdvancedLevelHUD.Locale.Get("İnşa edilen yapı veya istasyonun tüm malzeme bedelini anında geri kazanma şansı."), SkillDisplayKind.PercentDouble, 0.1, 0.5, 20.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Harç Bereketi"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda inşa edilen her yapıda kesin ek hammadde verir; seviye arttıkça miktar yükselir."), SkillDisplayKind.GuaranteedYield, 0.1, 0.3, 8.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Kale inşaatı ve onarım eylemlerinden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }),

            BuildCraft("Workbench", global::AdvancedLevelHUD.Locale.Get("Üretim Tezgâhı"), 5, global::AdvancedLevelHUD.Locale.Get("Tezgâh Hızı"), global::AdvancedLevelHUD.Locale.Get("Usta Eli"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her tezgâh üretiminde kesin ek taş hammadde verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("Sawmill", global::AdvancedLevelHUD.Locale.Get("Kereste Fabrikası"), 6, global::AdvancedLevelHUD.Locale.Get("Kesim Hızı"), global::AdvancedLevelHUD.Locale.Get("Talaş Bereketi"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her kereste kesiminde kesin ek odun kazandırır; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.3, 8.0),
            BuildCraft("Grinder", global::AdvancedLevelHUD.Locale.Get("Öğütücü"), 7, global::AdvancedLevelHUD.Locale.Get("Öğütme Hızı"), global::AdvancedLevelHUD.Locale.Get("İnce Elek"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her öğütme işleminde kesin ek taş tozu verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("Furnace", global::AdvancedLevelHUD.Locale.Get("Ocak"), 8, global::AdvancedLevelHUD.Locale.Get("Eritme Hızı"), global::AdvancedLevelHUD.Locale.Get("Cüruf Arıtımı"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her eritme işleminde kesin ek cevher geri kazandırır; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("Anvil", global::AdvancedLevelHUD.Locale.Get("Örs"), 9, global::AdvancedLevelHUD.Locale.Get("Dövme Hızı"), global::AdvancedLevelHUD.Locale.Get("Kusursuz Su Verme"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her dövme işleminde kesin ek demir cevheri verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("AncestralForge", global::AdvancedLevelHUD.Locale.Get("Ata Ocağı"), 10, global::AdvancedLevelHUD.Locale.Get("Onarım Hızı"), global::AdvancedLevelHUD.Locale.Get("Kadim Kıvılcım"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her onarım ve füzyonda kesin ek Stygian kristali verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedShardYield, 0.1, 0.4, 12.0),
            BuildCraft("AlchemyTable", global::AdvancedLevelHUD.Locale.Get("Kimya Masası"), 11, global::AdvancedLevelHUD.Locale.Get("Damıtma Hızı"), global::AdvancedLevelHUD.Locale.Get("Saf Damıtım"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her simya işleminde kesin ek kan gülü verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("GemCutting", global::AdvancedLevelHUD.Locale.Get("Cevher Kesme Masası"), 12, global::AdvancedLevelHUD.Locale.Get("Kesim Hızı"), global::AdvancedLevelHUD.Locale.Get("Prizma Yontusu"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her cevher kesiminde kesin ek mücevher tozu verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0),
            BuildCraft("TailoringBench", global::AdvancedLevelHUD.Locale.Get("Terzi Tezgâhı"), 13, global::AdvancedLevelHUD.Locale.Get("Dokuma Hızı"), global::AdvancedLevelHUD.Locale.Get("Sıkı Dokuma"), global::AdvancedLevelHUD.Locale.Get("Aktif olduğunda her dokuma işleminde kesin ek bitki lifi verir; seviye arttıkça miktar artar."), SkillDisplayKind.GuaranteedYield, 0.1, 0.2, 6.0)
        };

        (string Key, string Name)[] weapons =
        {
            ("Sword", global::AdvancedLevelHUD.Locale.Get("Kılıç")),
            ("Axes", global::AdvancedLevelHUD.Locale.Get("Balta")),
            ("Mace", global::AdvancedLevelHUD.Locale.Get("Topuz")),
            ("Spear", global::AdvancedLevelHUD.Locale.Get("Mızrak")),
            ("Reaper", global::AdvancedLevelHUD.Locale.Get("Tırpan")),
            ("Slashers", global::AdvancedLevelHUD.Locale.Get("Hançer")),
            ("Crossbow", global::AdvancedLevelHUD.Locale.Get("Arbalet")),
            ("Pistols", global::AdvancedLevelHUD.Locale.Get("Tabanca")),
            ("Greatsword", global::AdvancedLevelHUD.Locale.Get("Büyük Kılıç")),
            ("Longbow", global::AdvancedLevelHUD.Locale.Get("Uzun Yay")),
            ("Whip", global::AdvancedLevelHUD.Locale.Get("Kırbaç")),
            ("Daggers", global::AdvancedLevelHUD.Locale.Get("Bıçaklar")),
            ("Claws", global::AdvancedLevelHUD.Locale.Get("Pençeler")),
            ("Twinblades", global::AdvancedLevelHUD.Locale.Get("Çift Bıçak")),
            ("Unarmed", global::AdvancedLevelHUD.Locale.Get("Silahsız"))
        };

        for (int i = 0; i < weapons.Length; i++)
        {
            var w = weapons[i];
            list.Add(new BranchMeta(w.Key, w.Name, BranchGroup.Weapon, 14 + i, new[]
            {
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Saldırı Hasarı"), global::AdvancedLevelHUD.Locale.Get("Silah vuruşlarına eklenen doğrudan fiziksel hasar."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 40.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kritik Hasar"), global::AdvancedLevelHUD.Locale.Get("Kritik vuruşlara eklenen ekstra patlayıcı hasar."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 50.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Can Çalma"), global::AdvancedLevelHUD.Locale.Get("Her isabetli darbede kazanılan doğrudan yaşam puanı."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 25.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Saldırı Hızı"), global::AdvancedLevelHUD.Locale.Get("Silah vuruş ve yetenek kullanma hızını yüzdelik olarak artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 30.0),
                new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Bu silahla kazanılan savaş deneyimi artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
            }));
        }

        list.Add(BuildSpell("BloodMagic", global::AdvancedLevelHUD.Locale.Get("Kan Büyüsü"), 29, global::AdvancedLevelHUD.Locale.Get("Kanama Yükü"),
            global::AdvancedLevelHUD.Locale.Get("Büyü isabetinde hedefe süreli kanama hasarı uygular."), SkillDisplayKind.SpellBlood));
        list.Add(BuildSpell("UnholyMagic", global::AdvancedLevelHUD.Locale.Get("Lanet Büyüsü"), 30, global::AdvancedLevelHUD.Locale.Get("Veba Patlaması"),
            global::AdvancedLevelHUD.Locale.Get("Veba uygular; hedef ölürse çevresindeki düşmanlara patlama hasarı verir."), SkillDisplayKind.SpellUnholy));
        list.Add(BuildSpell("IllusionMagic", global::AdvancedLevelHUD.Locale.Get("İllüzyon Büyüsü"), 31, global::AdvancedLevelHUD.Locale.Get("Hayalet Yankısı"),
            global::AdvancedLevelHUD.Locale.Get("Gecikmeli ikinci hayalet darbesi vurur ve büyücüyü iyileştirir."), SkillDisplayKind.SpellIllusion));
        list.Add(BuildSpell("FrostMagic", global::AdvancedLevelHUD.Locale.Get("Buz Büyüsü"), 32, global::AdvancedLevelHUD.Locale.Get("Buz Kırılması"),
            global::AdvancedLevelHUD.Locale.Get("Ayaz mührü bırakır; mühürlü hedefe vuruşta kırılma hasarı patlatır."), SkillDisplayKind.SpellFrost));
        list.Add(BuildSpell("ChaosMagic", global::AdvancedLevelHUD.Locale.Get("Kaos Büyüsü"), 33, global::AdvancedLevelHUD.Locale.Get("Kaos İnfilakı"),
            global::AdvancedLevelHUD.Locale.Get("Kaos yanığı bırakır ve çevredeki rakiplere alan infilakı saçar."), SkillDisplayKind.SpellChaos));
        list.Add(BuildSpell("StormMagic", global::AdvancedLevelHUD.Locale.Get("Fırtına Büyüsü"), 34, global::AdvancedLevelHUD.Locale.Get("Zincirleme Yıldırım"),
            global::AdvancedLevelHUD.Locale.Get("Yakındaki düşmanlar arasında yıldırım arkı sıçratır."), SkillDisplayKind.SpellStorm));

        list.Add(new BranchMeta("WolfForm", global::AdvancedLevelHUD.Locale.Get("Kurt Formu"), BranchGroup.Form, 35, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Sürü Sürati"), global::AdvancedLevelHUD.Locale.Get("Kurt formundayken koşu ve takip hızını artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 20.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Pençe Sıçraması"), global::AdvancedLevelHUD.Locale.Get("Kurt formu sıçrama ve uluma bekleme süresini azaltır."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Vahşi Post"), global::AdvancedLevelHUD.Locale.Get("Kurt formunda düşmanlardan alınan düz hasarı düşürür."), SkillDisplayKind.FlatMitigation, 0.1, 0.5, 25.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Avcı İçgüdüsü"), global::AdvancedLevelHUD.Locale.Get("Kurt formunda katetme verimini ve ustalık kazanımını artırır."), SkillDisplayKind.PercentMastery, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Kurt formundan kazanılan deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        }));

        list.Add(new BranchMeta("BearForm", global::AdvancedLevelHUD.Locale.Get("Ayı Formu"), BranchGroup.Form, 36, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kaya Post"), global::AdvancedLevelHUD.Locale.Get("Ayı formundayken alınan düz hasarı önemli ölçüde azaltır."), SkillDisplayKind.FlatMitigation, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Yıkıcı Pençe"), global::AdvancedLevelHUD.Locale.Get("Ayı formu ezme ve kükreme vuruşlarına düz hasar ekler."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 40.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ağır Adım"), global::AdvancedLevelHUD.Locale.Get("Ayı formunda hareket hızını dengeli biçimde artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 18.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kükreme İvmesi"), global::AdvancedLevelHUD.Locale.Get("Ayı formu yeteneklerinin bekleme süresini yüzdelik düşürür."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Ayı formundan kazanılan deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        }));

        list.Add(new BranchMeta("RatForm", global::AdvancedLevelHUD.Locale.Get("Sıçan Formu"), BranchGroup.Form, 37, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Gölge Adımı"), global::AdvancedLevelHUD.Locale.Get("Sıçan formunda sinsi ilerleme hızını artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 22.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kemirgen Çevikliği"), global::AdvancedLevelHUD.Locale.Get("Sıçan formunda fark edildiğinde alınan düz hasarı azaltır."), SkillDisplayKind.FlatMitigation, 0.1, 0.5, 25.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Sessiz Süzülüş"), global::AdvancedLevelHUD.Locale.Get("Düşman yakınında gizlenirken kazanılan ustalık verimini artırır."), SkillDisplayKind.PercentMastery, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kaçış Refleksi"), global::AdvancedLevelHUD.Locale.Get("Sıçan formu geçiş ve bekleme süresini yüzdelik kısaltır."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Sıçan formundan kazanılan deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        }));

        list.Add(new BranchMeta("BatForm", global::AdvancedLevelHUD.Locale.Get("Yarasa Formu"), BranchGroup.Form, 38, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Gece Kanadı"), global::AdvancedLevelHUD.Locale.Get("Yarasa formunda hava süzülüş hızını artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 20.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Alacakaranlık Süzülüşü"), global::AdvancedLevelHUD.Locale.Get("Uçuş mesafesinden elde edilen ustalık verimini yükseltir."), SkillDisplayKind.PercentMastery, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kanat Dayanımı"), global::AdvancedLevelHUD.Locale.Get("Yarasa formundayken alınan düz hasarı azaltır."), SkillDisplayKind.FlatMitigation, 0.1, 0.5, 25.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Yüksek İrtifa"), global::AdvancedLevelHUD.Locale.Get("Yarasa formu bekleme süresini yüzdelik düşürür."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Yarasa formundan kazanılan deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        }));

        list.Add(new BranchMeta("Cavalry", global::AdvancedLevelHUD.Locale.Get("Süvari"), BranchGroup.Form, 39, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Dörtnala Hız"), global::AdvancedLevelHUD.Locale.Get("Binek azami dörtnala süratini artırır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 18.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Kıvrak Dizgin"), global::AdvancedLevelHUD.Locale.Get("Binek dönüş çevikliğini ve hızlanma ivmesini geliştirir."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 22.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Matara Tasarrufu"), global::AdvancedLevelHUD.Locale.Get("Bineğin su tüketim süresini uzatarak bakım sıklığını azaltır."), SkillDisplayKind.PercentMastery, 0.1, 0.5, 35.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Eyer Zırhı"), global::AdvancedLevelHUD.Locale.Get("Binek üzerindeyken binici ve bineğin aldığı düz hasarı azaltır."), SkillDisplayKind.FlatMitigation, 0.1, 0.5, 30.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Binek sürüşünden kazanılan süvari deneyimi artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        }));

        return list;
    }

    private static BranchMeta BuildCraft(
        string key,
        string displayName,
        int order,
        string speedTitle,
        string catalystTitle,
        string catalystDesc,
        SkillDisplayKind catalystKind,
        double catMin,
        double catMax,
        double catCap)
    {
        return new BranchMeta(key, displayName, BranchGroup.Craft, order, new[]
        {
            new SubskillMeta(speedTitle, global::AdvancedLevelHUD.Locale.Get("İstasyondaki üretim, eritme ve işleme süresini doğrudan kısaltır."), SkillDisplayKind.PercentSpeed, 0.1, 0.5, 30.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelHUD.Locale.Get("Harcanan hammaddelerin bir kısmını şansa bağlı olmadan kesin birikimle iade eder."), SkillDisplayKind.PercentRefund, 0.1, 0.5, 25.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Çifte Üretim"), global::AdvancedLevelHUD.Locale.Get("Tamamlanan üretimden hiçbir ek bedel olmadan 2 kat ürün alma şansı."), SkillDisplayKind.PercentDouble, 0.1, 0.5, 20.0),
            new SubskillMeta(catalystTitle, catalystDesc, catalystKind, catMin, catMax, catCap),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Bu istasyondaki üretimlerden kazanılan kesin deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        });
    }

    private static BranchMeta BuildSpell(string key, string name, int order, string sigName, string sigDesc, SkillDisplayKind sigKind)
    {
        return new BranchMeta(key, name, BranchGroup.Spell, order, new[]
        {
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Büyü Kudreti"), global::AdvancedLevelHUD.Locale.Get("Büyü isabetlerine eklenen doğrudan büyü hasarı."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 40.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Yıkıcı Kritik"), global::AdvancedLevelHUD.Locale.Get("Kritik büyü vuruşlarına eklenen ekstra hasar."), SkillDisplayKind.FlatDamage, 0.1, 0.5, 50.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Büyü Akışı"), global::AdvancedLevelHUD.Locale.Get("Bu okuldaki büyülerin bekleme süresini yüzdelik olarak düşürür."), SkillDisplayKind.PercentCooldown, 0.1, 0.5, 35.0),
            new SubskillMeta(sigName, sigDesc, sigKind, 0.1, 0.5, 100.0),
            new SubskillMeta(global::AdvancedLevelHUD.Locale.Get("Ekstra XP"), global::AdvancedLevelHUD.Locale.Get("Bu büyü okulunda kazanılan deneyim artışı."), SkillDisplayKind.PercentXp, 0.1, 0.5, 50.0)
        });
    }
}
