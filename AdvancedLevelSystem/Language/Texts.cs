using System;
using System.Collections.Generic;
using System.Globalization;
using AdvancedLevelSystem.Domain;

namespace AdvancedLevelSystem.Language;

public static class Texts
{
    static Texts() { }

    // CULTURE
    public static CultureInfo TurkishCulture => Locale.Culture;

    // PLUGIN_LOGS
    public static string ClientBridgeReady => global::AdvancedLevelSystem.Locale.Get("AdvancedLevelSystem istemci ve kayan yazı kancaları hazır. Veri klasörü: {0}");
    public static string ServerSystemLoaded => global::AdvancedLevelSystem.Locale.Get("AdvancedLevelSystem sunucuda aktif (Toplama + Üretim Tezgâhları + 15 Silah + 6 Büyü). Klasör: {0}");
    public static string ServerSystemUnloaded => global::AdvancedLevelSystem.Locale.Get("AdvancedLevelSystem kapatıldı. Kaydedilen oyuncu sayısı: {0}");
    public static string ServerLaunchSynced => global::AdvancedLevelSystem.Locale.Get("Yerel sunucu başlatılıyor; AdvancedLevelSystem otomatik eşitlemesi tamamlandı.");
    public static string PatchError => global::AdvancedLevelSystem.Locale.Get("{0} kancası uygulanırken hata oluştu: {1}");
    public static string RuntimeWarning => global::AdvancedLevelSystem.Locale.Get("{0} sırasında uyarı oluştu: {1}");
    public static string StoreLoadWarning => global::AdvancedLevelSystem.Locale.Get("Oyuncu kayıt dosyası okunamadı, yedekten veya sıfırdan devam ediliyor: {0}");
    public static string StoreSaveWarning => global::AdvancedLevelSystem.Locale.Get("Oyuncu kayıt dosyası diske yazılamadı: {0}");

    // CONFIG_DESCRIPTIONS
    public static string DescEnabled => global::AdvancedLevelSystem.Locale.Get("Seviye ve yetenek sistemini etkinleştirir.");
    public static string DescBaseXp => global::AdvancedLevelSystem.Locale.Get("Seviye 0'dan Seviye 1'e geçmek için gereken başlangıç XP miktarı.");
    public static string DescGlobalXpMultiplier => global::AdvancedLevelSystem.Locale.Get("Tüm dallarda kazanılan XP için genel çarpan.");
    public static string DescVBloodBonusMultiplier => global::AdvancedLevelSystem.Locale.Get("V-Kanı (V-Blood) bosslarından kazanılan ekstra XP çarpanı.");
    public static string DescSkullBonusMultiplier => global::AdvancedLevelSystem.Locale.Get("Kuru kafa işaretli (oyuncudan 10+ seviye yüksek) düşmanlardan kazanılan ek XP çarpanı.");
    public static string DescEliteBonusMultiplier => global::AdvancedLevelSystem.Locale.Get("Elit, isimli ve kapı muhafızı türündeki güçlü düşmanlardan kazanılan ek XP çarpanı.");
    public static string DescShowXpFloating => global::AdvancedLevelSystem.Locale.Get("Kazanılan XP miktarını ana dal rengine göre ekranda kayan yazı olarak gösterir.");
    public static string DescShowBonusResFloating => global::AdvancedLevelSystem.Locale.Get("Ek kaynak ve ek eşya kazanımlarını farklı renkte kayan sayı olarak gösterir.");
    public static string DescShowLevelUpFloating => global::AdvancedLevelSystem.Locale.Get("Seviye atlandığında ekranda kayan yükseliş bildirimi gösterir.");
    public static string DescShowProcFloating => global::AdvancedLevelSystem.Locale.Get("Tek Vuruş, Alan Hasadı, Çifte Üretim ve Bereketli Girdap tetiklenmelerini kayan yazı olarak gösterir.");
    public static string DescMultiHarvestBaseRadius => global::AdvancedLevelSystem.Locale.Get("Eski uyumluluk ayarı (Alan Hasadı doğrudan yetenek yarıçapını kullanır).");
    public static string DescMultiHarvestBonusRadius => global::AdvancedLevelSystem.Locale.Get("Eski uyumluluk ayarı (Alan Hasadı doğrudan yetenek yarıçapını kullanır).");
    public static string DescMultiHarvestMaxTargets => global::AdvancedLevelSystem.Locale.Get("Alan Hasadı ile tek darbede aynı anda hasat edilebilecek üst kaynak sınırı.");

    // FLOATING_TEXT_TEMPLATES
    public const string FloatXpGain = "+{0} {1} XP";
    public const string FloatTaggedXpGain = "+{0} {1} XP ({2})";
    public static string FloatVBloodXpGain => global::AdvancedLevelSystem.Locale.Get("+{0} {1} XP (V-Kanı)");
    public static string TagSkull => global::AdvancedLevelSystem.Locale.Get("Kuru Kafa");
    public static string TagElite => global::AdvancedLevelSystem.Locale.Get("Elit");
    public static string TagSkullElite => global::AdvancedLevelSystem.Locale.Get("Kuru Kafa - Elit");
    public static string TagMassiveNode => global::AdvancedLevelSystem.Locale.Get("Dev Kaynak");
    public static string TagRichNode => global::AdvancedLevelSystem.Locale.Get("Zengin");
    public static string TagAncestralCraft => global::AdvancedLevelSystem.Locale.Get("Kadim İşçilik");
    public static string TagMasterworkCraft => global::AdvancedLevelSystem.Locale.Get("Usta İşi");
    public static string FloatBonusResource => global::AdvancedLevelSystem.Locale.Get("+{0} Ek {1}");
    public static string FloatLevelUp => global::AdvancedLevelSystem.Locale.Get("[*] {0} Sv.{1} ({2})");
    public static string FloatMastered => global::AdvancedLevelSystem.Locale.Get("[*] {0} USTALIK TAMAMLANDI!");
    public static string FloatOneShot => global::AdvancedLevelSystem.Locale.Get("{0}: Tek Vuruş!");
    public static string FloatMultiHarvest => global::AdvancedLevelSystem.Locale.Get("{0}: Alan Hasadı x{1}");
    public static string FloatDoubleCraft => global::AdvancedLevelSystem.Locale.Get("Çifte Üretim! (+{0} {1})");
    public static string FloatFreeBuild => global::AdvancedLevelSystem.Locale.Get("Bedelsiz İnşa! (+{0} {1})");
    public static string FloatMaterialRefund => global::AdvancedLevelSystem.Locale.Get("Tasarruf: +{0} {1}");
    public static string FloatCraftMaterialReturn => global::AdvancedLevelSystem.Locale.Get("{0}: {1} {2} geri kazanıldı");
    public static string TagGrandStructure => global::AdvancedLevelSystem.Locale.Get("Büyük Yapı");
    public static string TagRepair => global::AdvancedLevelSystem.Locale.Get("Onarım");
    public static string FloatVortexSaved => global::AdvancedLevelSystem.Locale.Get("Bereketli Girdap!");
    public static string FloatPlagueBurst => global::AdvancedLevelSystem.Locale.Get("Veba Patlaması! (x{0})");
    public static string FloatPhantomEcho => global::AdvancedLevelSystem.Locale.Get("Hayalet Yankısı!");
    public static string FloatFrostShatter => global::AdvancedLevelSystem.Locale.Get("Derin Ayaz Kırılması!");
    public static string FloatChaosBlast => global::AdvancedLevelSystem.Locale.Get("Kaos İnfilakı! (x{0})");
    public static string FloatChainLightning => global::AdvancedLevelSystem.Locale.Get("Zincirleme Yıldırım! (x{0})");
    public static string FloatFocusSet => global::AdvancedLevelSystem.Locale.Get("{0}: {1} Odaklandı");
    public static string FloatFocusCleared => global::AdvancedLevelSystem.Locale.Get("{0}: Odak Kaldırıldı");
    public static string FloatBranchRedistributed => global::AdvancedLevelSystem.Locale.Get("{0} Yeniden Dağıtıldı (-{1} Kan Özü)");
    public static string FloatInsufficientEssence => global::AdvancedLevelSystem.Locale.Get("Yetersiz Kan Özü ({0}/{1})");
    public static string TagGallop => global::AdvancedLevelSystem.Locale.Get("Dörtnala");
    public static string TagStealth => global::AdvancedLevelSystem.Locale.Get("Sinsi");

    // CHAT_COMMAND_MESSAGES
    public static string ChatCmdHeader => global::AdvancedLevelSystem.Locale.Get("<color=#FFB703>--- Yetenek Özeti ({0}) ---</color>");
    public static string ChatCmdSummaryLine => global::AdvancedLevelSystem.Locale.Get("<color=#8ECAE6>· {0}:</color> <color=#90BE6D>Sv.{1}</color> <color=#F1FAEE>({2}/{3} XP)</color>");
    public static string ChatCmdEmptyHint => global::AdvancedLevelSystem.Locale.Get("<color=#A8DADC>Henüz ilerleme yok. Kaynak toplayarak, üretim yaparak veya savaşarak XP kazanabilirsin! Detay için:</color> <color=#FFB703>!seviye örs</color>");
    public static string ChatCmdFooterHint => global::AdvancedLevelSystem.Locale.Get("<color=#A8DADC>Alt özellikleri görmek için:</color> <color=#FFB703>!seviye &lt;dal adı&gt;</color> <color=#A8DADC>(örn. !seviye oduncu | !seviye süvari)</color>");
    public static string ChatCmdBranchTitle => global::AdvancedLevelSystem.Locale.Get("<color=#FFB703>--- {0} · Seviye {1} ({2}/{3} XP) ---</color>");
    public static string ChatCmdSkillLine => global::AdvancedLevelSystem.Locale.Get("<color=#A8DADC>  > {0}:</color> <color=#90BE6D>Sv.{1}</color> · <color=#FFB703>{2}</color>");
    public static string ChatCmdBranchNotFound => global::AdvancedLevelSystem.Locale.Get("<color=#E63946>Dal bulunamadı:</color> <color=#F1FAEE>{0}</color>. Örnek: <color=#FFB703>!seviye oduncu</color>, <color=#FFB703>!seviye süvari</color>");
    public static string ChatCmdFocusUpdated => global::AdvancedLevelSystem.Locale.Get("<color=#90BE6D>{0}</color> dalında odak güncellendi: <color=#FFB703>{1}</color>");
    public static string ChatCmdRedistributed => global::AdvancedLevelSystem.Locale.Get("<color=#90BE6D>{0}</color> alt becerileri yeniden dağıtıldı (<color=#E63946>-{1} Kan Özü</color>).");
    public static string ChatCmdNeedEssence => global::AdvancedLevelSystem.Locale.Get("<color=#E63946>Yetersiz Kan Özü:</color> Envanterde <color=#F1FAEE>{0}/{1}</color> Kan Özü bulunuyor.");
    public static string ChatCmdNeedLevel => global::AdvancedLevelSystem.Locale.Get("<color=#E63946>{0}</color> dalında yeniden dağıtılacak seviye bulunmuyor.");

    // BRANCH_NAMES
    private static readonly Dictionary<BranchId, string> BranchNames = new()
    {
        [BranchId.Lumberjack] = global::AdvancedLevelSystem.Locale.Get("Oduncu"),
        [BranchId.Miner] = global::AdvancedLevelSystem.Locale.Get("Madenci"),
        [BranchId.Gardener] = global::AdvancedLevelSystem.Locale.Get("Bahçıvan"),
        [BranchId.Fishing] = global::AdvancedLevelSystem.Locale.Get("Balıkçılık"),
        [BranchId.Unarmed] = global::AdvancedLevelSystem.Locale.Get("Yumruk"),
        [BranchId.Sword] = global::AdvancedLevelSystem.Locale.Get("Kılıç"),
        [BranchId.Greatsword] = global::AdvancedLevelSystem.Locale.Get("Büyük Kılıç"),
        [BranchId.Axes] = global::AdvancedLevelSystem.Locale.Get("Balta"),
        [BranchId.Mace] = global::AdvancedLevelSystem.Locale.Get("Gürz"),
        [BranchId.Spear] = global::AdvancedLevelSystem.Locale.Get("Mızrak"),
        [BranchId.Reaper] = global::AdvancedLevelSystem.Locale.Get("Tırpan"),
        [BranchId.Slashers] = global::AdvancedLevelSystem.Locale.Get("Biçiciler"),
        [BranchId.Whip] = global::AdvancedLevelSystem.Locale.Get("Kırbaç"),
        [BranchId.Claws] = global::AdvancedLevelSystem.Locale.Get("Pençeler"),
        [BranchId.Twinblades] = global::AdvancedLevelSystem.Locale.Get("Çift Bıçak"),
        [BranchId.Crossbow] = global::AdvancedLevelSystem.Locale.Get("Arbalet"),
        [BranchId.Longbow] = global::AdvancedLevelSystem.Locale.Get("Uzun Yay"),
        [BranchId.Pistols] = global::AdvancedLevelSystem.Locale.Get("Tabancalar"),
        [BranchId.Daggers] = global::AdvancedLevelSystem.Locale.Get("Fırlatma Hançerleri"),
        [BranchId.BloodMagic] = global::AdvancedLevelSystem.Locale.Get("Kan Büyüsü"),
        [BranchId.UnholyMagic] = global::AdvancedLevelSystem.Locale.Get("Kafir Büyüsü"),
        [BranchId.IllusionMagic] = global::AdvancedLevelSystem.Locale.Get("İllüzyon Büyüsü"),
        [BranchId.FrostMagic] = global::AdvancedLevelSystem.Locale.Get("Buz Büyüsü"),
        [BranchId.ChaosMagic] = global::AdvancedLevelSystem.Locale.Get("Kaos Büyüsü"),
        [BranchId.StormMagic] = global::AdvancedLevelSystem.Locale.Get("Fırtına Büyüsü"),
        [BranchId.Workbench] = global::AdvancedLevelSystem.Locale.Get("Basit Tezgâh"),
        [BranchId.Sawmill] = global::AdvancedLevelSystem.Locale.Get("Kereste Bıçkısı"),
        [BranchId.Furnace] = global::AdvancedLevelSystem.Locale.Get("Eritme Ocağı"),
        [BranchId.Anvil] = global::AdvancedLevelSystem.Locale.Get("Örs ve Demirci"),
        [BranchId.AncestralForge] = global::AdvancedLevelSystem.Locale.Get("Ata Ocağı"),
        [BranchId.AlchemyTable] = global::AdvancedLevelSystem.Locale.Get("Simya Masası"),
        [BranchId.GemCutting] = global::AdvancedLevelSystem.Locale.Get("Cevher Kesme Masası"),
        [BranchId.TailoringBench] = global::AdvancedLevelSystem.Locale.Get("Terzi Tezgâhı"),
        [BranchId.WolfForm] = global::AdvancedLevelSystem.Locale.Get("Kurt Formu"),
        [BranchId.BearForm] = global::AdvancedLevelSystem.Locale.Get("Ayı Formu"),
        [BranchId.RatForm] = global::AdvancedLevelSystem.Locale.Get("Sıçan Formu"),
        [BranchId.BatForm] = global::AdvancedLevelSystem.Locale.Get("Yarasa Formu"),
        [BranchId.Cavalry] = global::AdvancedLevelSystem.Locale.Get("Süvari"),
        [BranchId.Grinder] = global::AdvancedLevelSystem.Locale.Get("Öğütücü"),
        [BranchId.Construction] = global::AdvancedLevelSystem.Locale.Get("İnşaat")
    };

    // SUBSKILL_NAMES
    private static readonly string[] WeaponSkillNames =
    {
        global::AdvancedLevelSystem.Locale.Get("Saldırı Hasarı"),
        global::AdvancedLevelSystem.Locale.Get("Kritik Hasar"),
        global::AdvancedLevelSystem.Locale.Get("Can Çalma"),
        global::AdvancedLevelSystem.Locale.Get("Saldırı Hızı"),
        global::AdvancedLevelSystem.Locale.Get("Ekstra XP")
    };

    private static readonly Dictionary<BranchId, string[]> CustomSkillNames = new()
    {
        [BranchId.Lumberjack] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelSystem.Locale.Get("Ekstra Eşya"), global::AdvancedLevelSystem.Locale.Get("Alan Hasadı"), global::AdvancedLevelSystem.Locale.Get("Tek Vuruş"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Miner] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelSystem.Locale.Get("Ekstra Eşya"), global::AdvancedLevelSystem.Locale.Get("Alan Hasadı"), global::AdvancedLevelSystem.Locale.Get("Tek Vuruş"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Gardener] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Kaynak"), global::AdvancedLevelSystem.Locale.Get("Nadir Filiz"), global::AdvancedLevelSystem.Locale.Get("Alan Hasadı"), global::AdvancedLevelSystem.Locale.Get("Tek Vuruş"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Fishing] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Av"), global::AdvancedLevelSystem.Locale.Get("Nadir Hazine"), global::AdvancedLevelSystem.Locale.Get("Hızlı Çekiş"), global::AdvancedLevelSystem.Locale.Get("Bereketli Girdap"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.BloodMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Can Yakma"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.UnholyMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Veba Çürümesi"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.IllusionMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Hayalet Yankısı"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.FrostMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Derin Ayaz"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.ChaosMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Kaos İnfilakı"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.StormMagic] = new[] { global::AdvancedLevelSystem.Locale.Get("Ekstra Hasar"), global::AdvancedLevelSystem.Locale.Get("Kritik Büyü Hasarı"), global::AdvancedLevelSystem.Locale.Get("Cooldown Azaltma"), global::AdvancedLevelSystem.Locale.Get("Zincirleme Yıldırım"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Workbench] = new[] { global::AdvancedLevelSystem.Locale.Get("Hızlı Üretim"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Üretim"), global::AdvancedLevelSystem.Locale.Get("Usta Eli"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Sawmill] = new[] { global::AdvancedLevelSystem.Locale.Get("Hızlı Biçim"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Üretim"), global::AdvancedLevelSystem.Locale.Get("Talaş Bereketi"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Furnace] = new[] { global::AdvancedLevelSystem.Locale.Get("Harlı Ateş"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Eritim"), global::AdvancedLevelSystem.Locale.Get("Cüruf Arıtımı"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Anvil] = new[] { global::AdvancedLevelSystem.Locale.Get("Hızlı Dövüm"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Döküm"), global::AdvancedLevelSystem.Locale.Get("Kusursuz Su Verme"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.AncestralForge] = new[] { global::AdvancedLevelSystem.Locale.Get("Kadim Har"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte İşleme"), global::AdvancedLevelSystem.Locale.Get("Kadim Kıvılcım"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.AlchemyTable] = new[] { global::AdvancedLevelSystem.Locale.Get("Hızlı Kaynatma"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte İksir"), global::AdvancedLevelSystem.Locale.Get("Saf Damıtım"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.GemCutting] = new[] { global::AdvancedLevelSystem.Locale.Get("Hassas Kesim"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Kesim"), global::AdvancedLevelSystem.Locale.Get("Prizma Yontusu"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.TailoringBench] = new[] { global::AdvancedLevelSystem.Locale.Get("Seri Dokuma"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Dikim"), global::AdvancedLevelSystem.Locale.Get("Sıkı Dokuma"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.WolfForm] = new[] { global::AdvancedLevelSystem.Locale.Get("Sürü Sürati"), global::AdvancedLevelSystem.Locale.Get("Pençe Sıçraması"), global::AdvancedLevelSystem.Locale.Get("Vahşi Post"), global::AdvancedLevelSystem.Locale.Get("Avcı İçgüdüsü"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.BearForm] = new[] { global::AdvancedLevelSystem.Locale.Get("Kaya Post"), global::AdvancedLevelSystem.Locale.Get("Yıkıcı Pençe"), global::AdvancedLevelSystem.Locale.Get("Ağır Adım"), global::AdvancedLevelSystem.Locale.Get("Kükreme İvmesi"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.RatForm] = new[] { global::AdvancedLevelSystem.Locale.Get("Gölge Adımı"), global::AdvancedLevelSystem.Locale.Get("Kemirgen Çevikliği"), global::AdvancedLevelSystem.Locale.Get("Sessiz Süzülüş"), global::AdvancedLevelSystem.Locale.Get("Kaçış Refleksi"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.BatForm] = new[] { global::AdvancedLevelSystem.Locale.Get("Gece Kanadı"), global::AdvancedLevelSystem.Locale.Get("Alacakaranlık Süzülüşü"), global::AdvancedLevelSystem.Locale.Get("Kanat Dayanımı"), global::AdvancedLevelSystem.Locale.Get("Yüksek İrtifa"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Cavalry] = new[] { global::AdvancedLevelSystem.Locale.Get("Dörtnala Hız"), global::AdvancedLevelSystem.Locale.Get("Kıvrak Dizgin"), global::AdvancedLevelSystem.Locale.Get("Matara Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Eyer Zırhı"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Grinder] = new[] { global::AdvancedLevelSystem.Locale.Get("Öğütme Hızı"), global::AdvancedLevelSystem.Locale.Get("Malzeme Tasarrufu"), global::AdvancedLevelSystem.Locale.Get("Çifte Öğütüm"), global::AdvancedLevelSystem.Locale.Get("İnce Elek"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") },
        [BranchId.Construction] = new[] { global::AdvancedLevelSystem.Locale.Get("Şantiye Hızı"), global::AdvancedLevelSystem.Locale.Get("Mimari Tasarruf"), global::AdvancedLevelSystem.Locale.Get("Bedelsiz İnşa"), global::AdvancedLevelSystem.Locale.Get("Harç Bereketi"), global::AdvancedLevelSystem.Locale.Get("Ekstra XP") }
    };

    // ITEM_LABELS
    private static readonly Dictionary<string, string> FriendlyItemLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Item_Ingredient_Wood_Standard"] = global::AdvancedLevelSystem.Locale.Get("Odun"),
        ["Item_Ingredient_Wood_Cursed"] = global::AdvancedLevelSystem.Locale.Get("Lanetli Odun"),
        ["Item_Ingredient_Wood_Gloom"] = global::AdvancedLevelSystem.Locale.Get("Kasvet Odunu"),
        ["Item_Ingredient_Plank"] = global::AdvancedLevelSystem.Locale.Get("Kereste"),
        ["Item_Ingredient_ReinforcedPlank"] = global::AdvancedLevelSystem.Locale.Get("Güçlendirilmiş Kereste"),
        ["Item_Ingredient_Stone"] = global::AdvancedLevelSystem.Locale.Get("Taş"),
        ["Item_Ingredient_StoneBrick"] = global::AdvancedLevelSystem.Locale.Get("Taş Tuğla"),
        ["Item_Ingredient_StoneDust"] = global::AdvancedLevelSystem.Locale.Get("Taş Tozu"),
        ["Item_Ingredient_Stonedust"] = global::AdvancedLevelSystem.Locale.Get("Taş Tozu"),
        ["Item_Ingredient_GraveDust"] = global::AdvancedLevelSystem.Locale.Get("Mezar Tozu"),
        ["Item_Ingredient_SpectralDust"] = global::AdvancedLevelSystem.Locale.Get("Tayf Tozu"),
        ["Item_Ingredient_Pollen"] = global::AdvancedLevelSystem.Locale.Get("Polen"),
        ["Item_Ingredient_ClayMold"] = global::AdvancedLevelSystem.Locale.Get("Kil Kalıp"),
        ["Item_Ingredient_Whetstone"] = global::AdvancedLevelSystem.Locale.Get("Bileytaşı"),
        ["Item_Ingredient_CopperIngot"] = global::AdvancedLevelSystem.Locale.Get("Bakır Külçe"),
        ["Item_Ingredient_IronIngot"] = global::AdvancedLevelSystem.Locale.Get("Demir Külçe"),
        ["Item_Ingredient_DarkSilverIngot"] = global::AdvancedLevelSystem.Locale.Get("Kara Gümüş Külçe"),
        ["Item_Ingredient_GoldIngot"] = global::AdvancedLevelSystem.Locale.Get("Altın Külçe"),
        ["Item_Ingredient_RadiumAlloy"] = global::AdvancedLevelSystem.Locale.Get("Radyum Alaşımı"),
        ["Item_Ingredient_Glass"] = global::AdvancedLevelSystem.Locale.Get("Cam"),
        ["Item_Ingredient_Sulfur"] = global::AdvancedLevelSystem.Locale.Get("Kükürt"),
        ["Item_Ingredient_Mineral_CopperOre"] = global::AdvancedLevelSystem.Locale.Get("Bakır Cevheri"),
        ["Item_Ingredient_Mineral_IronOre"] = global::AdvancedLevelSystem.Locale.Get("Demir Cevheri"),
        ["Item_Ingredient_Mineral_SilverOre"] = global::AdvancedLevelSystem.Locale.Get("Gümüş Cevheri"),
        ["Item_Ingredient_Mineral_SulfurOre"] = global::AdvancedLevelSystem.Locale.Get("Sülfür Cevheri"),
        ["Item_Ingredient_Mineral_Quartz"] = global::AdvancedLevelSystem.Locale.Get("Kuvars"),
        ["Item_Ingredient_Mineral_GhostCrystal"] = global::AdvancedLevelSystem.Locale.Get("Hayalet Kristali"),
        ["Item_Ingredient_GoldenJewelry"] = global::AdvancedLevelSystem.Locale.Get("Altın Takı"),
        ["Item_Ingredient_GemDust"] = global::AdvancedLevelSystem.Locale.Get("Mücevher Tozu"),
        ["Item_Ingredient_Leather"] = global::AdvancedLevelSystem.Locale.Get("Deri"),
        ["Item_Ingredient_PristineLeather"] = global::AdvancedLevelSystem.Locale.Get("Kusursuz Deri"),
        ["Item_Ingredient_Cloth"] = global::AdvancedLevelSystem.Locale.Get("Kumaş"),
        ["Item_Ingredient_CottonYarn"] = global::AdvancedLevelSystem.Locale.Get("Pamuk İpliği"),
        ["Item_Ingredient_Silk"] = global::AdvancedLevelSystem.Locale.Get("İpek"),
        ["Item_Ingredient_GhostYarn"] = global::AdvancedLevelSystem.Locale.Get("Hayalet İpliği"),
        ["Item_Ingredient_CoarseThread"] = global::AdvancedLevelSystem.Locale.Get("Kaba İplik"),
        ["Item_Ingredient_Plant_PlantFiber"] = global::AdvancedLevelSystem.Locale.Get("Bitki Lifi"),
        ["Item_Ingredient_Plant_BloodRose"] = global::AdvancedLevelSystem.Locale.Get("Kan Gülü"),
        ["Item_Ingredient_Plant_FireBlossom"] = global::AdvancedLevelSystem.Locale.Get("Ateş Çiçeği"),
        ["Item_Ingredient_Plant_SnowFlower"] = global::AdvancedLevelSystem.Locale.Get("Kar Çiçeği"),
        ["Item_Ingredient_Plant_MourningLily"] = global::AdvancedLevelSystem.Locale.Get("Yas Zambağı"),
        ["Item_Ingredient_Plant_Cotton"] = global::AdvancedLevelSystem.Locale.Get("Pamuk"),
        ["Item_Ingredient_Plant_Sunflower"] = global::AdvancedLevelSystem.Locale.Get("Ayçiçeği"),
        ["Item_Ingredient_Plant_GhostShroom"] = global::AdvancedLevelSystem.Locale.Get("Hayalet Mantarı"),
        ["Item_Ingredient_Plant_SacredGrapes"] = global::AdvancedLevelSystem.Locale.Get("Kutsal Üzüm"),
        ["Item_Ingredient_Plant_PlagueBrier"] = global::AdvancedLevelSystem.Locale.Get("Veba Dikeni"),
        ["Item_Ingredient_Coin_Silver"] = global::AdvancedLevelSystem.Locale.Get("Gümüş Para"),
        ["Item_Ingredient_Coin_Copper"] = global::AdvancedLevelSystem.Locale.Get("Bakır Para"),
        ["Item_Ingredient_Book_Paper"] = global::AdvancedLevelSystem.Locale.Get("Kağıt"),
        ["Item_Ingredient_Book_Scroll"] = global::AdvancedLevelSystem.Locale.Get("Parşömen"),
        ["Item_Ingredient_Book_Schematic"] = global::AdvancedLevelSystem.Locale.Get("Şema"),
        ["Item_Ingredient_BloodEssence_T01"] = global::AdvancedLevelSystem.Locale.Get("Kan Özü"),
        ["Item_Ingredient_BloodEssence_T02"] = global::AdvancedLevelSystem.Locale.Get("Yüce Kan Özü"),
        ["Item_Ingredient_CrystalShard"] = global::AdvancedLevelSystem.Locale.Get("Stygian Kristali")
    };

    // FORMATTERS
    public static string GetBranchName(BranchId branch)
    {
        return BranchNames.TryGetValue(branch, out string? name) ? name : branch.ToString();
    }

    public static string GetSubskillName(BranchId branch, SkillSlot slot)
    {
        int index = (int)slot;
        if (CustomSkillNames.TryGetValue(branch, out var arr) && index >= 0 && index < arr.Length)
            return arr[index];

        return index >= 0 && index < WeaponSkillNames.Length ? WeaponSkillNames[index] : slot.ToString();
    }

    public static string FormatSkillValue(BranchId branch, SkillSlot slot, double val, bool deltaOnly = false)
    {
        var def = Branches.GetSkillDefinition(branch, slot);
        string fmt = def.Decimals == 2 ? "0.00" : "0.0";
        string num = val.ToString(fmt, TurkishCulture);

        return def.Kind switch
        {
            SkillValueKind.FlatCooldownSeconds => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("-{0} sn"), (object)(num)),
            SkillValueKind.PercentCooldown => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("-%{0} Bekleme"), (object)(num)),
            SkillValueKind.AreaRadius => $"+{num} m",
            SkillValueKind.PercentSpeed => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+%{0} Hız"), (object)(num)),
            SkillValueKind.PercentRefund => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+%{0} İade"), (object)(num)),
            SkillValueKind.PercentDouble => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("%{0} Şans"), (object)(num)),
            SkillValueKind.PercentCatalyst => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("%{0} Şans"), (object)(num)),
            SkillValueKind.TriggerScore => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("%{0} Şans"), (object)(num)),
            SkillValueKind.FlatBonusYield => val <= 0.0001
                ? global::AdvancedLevelSystem.Locale.Get("+0 Adet")
                : string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Adet ({1})"), (object)(Progression.ComputeGuaranteedCount(val, branch == BranchId.AncestralForge ? 2 : 1)), (object)(num)),
            SkillValueKind.FlatBonusDamage => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Hasar"), (object)(num)),
            SkillValueKind.FlatCritDamage => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Kritik"), (object)(num)),
            SkillValueKind.FlatLifeSteal => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Can"), (object)(num)),
            SkillValueKind.FlatAttackSpeed => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+%{0} Hız"), (object)(num)),
            SkillValueKind.FlatBonusXp => $"+{num} XP",
            SkillValueKind.SignaturePower => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Güç"), (object)(num)),
            SkillValueKind.FlatDamageReduction => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("-{0} Hasar"), (object)(num)),
            SkillValueKind.PercentMastery => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+%{0} Verim"), (object)(num)),
            _ => string.Format(global::AdvancedLevelSystem.Locale.Culture, global::AdvancedLevelSystem.Locale.Get("+{0} Puan"), (object)(num))
        };
    }

    public static string FormatAllSlotGains(double[] gains)
    {
        if (gains == null || gains.Length == 0)
            return global::AdvancedLevelSystem.Locale.Get("+0,1~0,5");

        var parts = new List<string>(gains.Length);
        for (int i = 0; i < gains.Length; i++)
        {
            if (gains[i] > 0.001)
                parts.Add("+" + gains[i].ToString("0.0", TurkishCulture));
        }

        return parts.Count > 0 ? string.Join(" · ", parts) : global::AdvancedLevelSystem.Locale.Get("Azami");
    }

    public static string GetFriendlyItemName(string prefabName)
    {
        if (string.IsNullOrWhiteSpace(prefabName))
            return global::AdvancedLevelSystem.Locale.Get("Eşya");

        if (FriendlyItemLabels.TryGetValue(prefabName, out string? tr))
            return tr;

        if (prefabName.Contains("Ingot", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Külçe");
        if (prefabName.Contains("Plank", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Kereste");
        if (prefabName.Contains("Potion", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Brew", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("İksir");
        if (prefabName.Contains("Fish", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Balık");
        if (prefabName.Contains("Seed", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Sapling", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Tohum");
        if (prefabName.Contains("Sapphire", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Ruby", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Emerald", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Topaz", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Amethyst", StringComparison.OrdinalIgnoreCase) || prefabName.Contains("Miststone", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Mücevher");
        if (prefabName.Contains("Wood", StringComparison.OrdinalIgnoreCase)) return global::AdvancedLevelSystem.Locale.Get("Odun");

        int lastUnderscore = prefabName.LastIndexOf('_');
        return lastUnderscore >= 0 && lastUnderscore + 1 < prefabName.Length ? prefabName[(lastUnderscore + 1)..] : prefabName;
    }

    public static string FormatXp(double value)
    {
        return Math.Round(value, 1).ToString("0.#", TurkishCulture);
    }

    public static string FoldTurkish(string input)
    {
        if (string.IsNullOrEmpty(input))
            return string.Empty;

        string s = input.Trim().ToLower(CultureInfo.GetCultureInfo("tr-TR"));
        return s.Replace('â', 'a').Replace('î', 'i').Replace('û', 'u')
                .Replace('ç', 'c').Replace('ğ', 'g').Replace('ı', 'i')
                .Replace('ö', 'o').Replace('ş', 's').Replace('ü', 'u');
    }

    public static bool TryFindBranchByTurkishQuery(string query, out BranchId found)
    {
        found = default;
        if (string.IsNullOrWhiteSpace(query))
            return false;

        string q = FoldTurkish(query);
        foreach (var kvp in BranchNames)
        {
            bool matches = Locale.Matches(query, kvp.Key.ToString());
            foreach (string variant in Locale.Variants(kvp.Value))
                matches |= FoldTurkish(variant).StartsWith(q, StringComparison.Ordinal);
            if (matches)
            {
                found = kvp.Key;
                return true;
            }
        }

        foreach (var kvp in BranchNames)
        {
            bool matches = false;
            foreach (string variant in Locale.Variants(kvp.Value))
                matches |= FoldTurkish(variant).Contains(q, StringComparison.Ordinal);
            if (matches)
            {
                found = kvp.Key;
                return true;
            }
        }

        return false;
    }

    // CROSS_MOD_SYNERGY
    public static string CrossTagNemesis => global::AdvancedLevelSystem.Locale.Get("İntikamcı Zaferi");
    public static string CrossTagMiniBoss => global::AdvancedLevelSystem.Locale.Get("Devriye Lideri");
    public static string CrossTagBossSynergy => global::AdvancedLevelSystem.Locale.Get("Boss Sinerjisi");
    public static string CrossBossMasteryRewardFmt => global::AdvancedLevelSystem.Locale.Get("<color=#e4c37a>[{0}]</color> <color=#f2ebe1>{1}</color> (+{2:0} XP) ve <color=#c785f5>{3}</color> (+{4:0} XP) ustalık kazandın!");
}
