using System.Globalization;

namespace AdvancedLevelHUD.Vocabulary;

public static class Captions
{
    // CULTURE
    public static CultureInfo Turkish => Locale.Culture;

    // HEADER_AND_NAVIGATION
    public static string MainTitle => global::AdvancedLevelHUD.Locale.Get("USTALIK KODEKSİ");
    public static string HeaderStatsFormat => global::AdvancedLevelHUD.Locale.Get("{0}   ·   Toplam Sv. {1}   ·   Aktif Dal {2}/40");
    public static string DefaultVampireName => global::AdvancedLevelHUD.Locale.Get("Vampir");

    public static string TabAll => global::AdvancedLevelHUD.Locale.Get("Tümü ({0})");
    public static string TabGather => global::AdvancedLevelHUD.Locale.Get("Toplama ({0})");
    public static string TabCraft => global::AdvancedLevelHUD.Locale.Get("Üretim ({0})");
    public static string TabWeapon => global::AdvancedLevelHUD.Locale.Get("Silah ({0})");
    public static string TabSpell => global::AdvancedLevelHUD.Locale.Get("Büyü ({0})");
    public static string TabForm => global::AdvancedLevelHUD.Locale.Get("Form ({0})");
    public static string TabPinned => global::AdvancedLevelHUD.Locale.Get("Takipte ({0})");

    public static string FilterActiveOnlyOn => global::AdvancedLevelHUD.Locale.Get("[+] Yalnız Aktifler");
    public static string FilterActiveOnlyOff => global::AdvancedLevelHUD.Locale.Get("Yalnız Aktifler");

    public static string SortByLevel => global::AdvancedLevelHUD.Locale.Get("Sırala: Seviye");
    public static string SortByCategory => global::AdvancedLevelHUD.Locale.Get("Sırala: Kategori");
    public static string SortByName => global::AdvancedLevelHUD.Locale.Get("Sırala: Alfabetik");

    public static string SettingsButtonOpen => global::AdvancedLevelHUD.Locale.Get("Görünüm");
    public static string SettingsButtonBack => global::AdvancedLevelHUD.Locale.Get("< Dallara Dön");
    public static string CloseGlyph => global::AdvancedLevelHUD.Locale.Get("X Kapat");

    // DETAIL_VIEW
    public static string LevelBigFormat => global::AdvancedLevelHUD.Locale.Get("SEVİYE {0}");
    public static string XpDetailFormat => global::AdvancedLevelHUD.Locale.Get("{0:0.#} / {1:0} XP  (%{2:0.#})   ·   Kalan {3:0.#} XP");
    public static string SubskillsSectionTitle => global::AdvancedLevelHUD.Locale.Get("ALT BECERİLER VE AKTİF KAZANIMLAR");
    public static string SubskillLevelBadge => global::AdvancedLevelHUD.Locale.Get("SV {0}");
    public static string SubskillInactive => global::AdvancedLevelHUD.Locale.Get("Kilitli");
    public static string PinActionAdd => global::AdvancedLevelHUD.Locale.Get("+ Takibe Ekle");
    public static string PinActionRemove => global::AdvancedLevelHUD.Locale.Get("Takipte");
    public static string FocusActionIdle => global::AdvancedLevelHUD.Locale.Get("Odakla");
    public static string FocusActionActive => global::AdvancedLevelHUD.Locale.Get("Odaklı");
    public static string ResetBranchFormat => global::AdvancedLevelHUD.Locale.Get("Sıfırla · {0} Kan Özü");
    public static string ResetBranchInactive => global::AdvancedLevelHUD.Locale.Get("Sıfırla (Sv.1+)");
    public static string EmptyBranchFilter => global::AdvancedLevelHUD.Locale.Get("Seçilen filtreye uygun aktif ustalık dalı bulunamadı.\nKaynak toplayarak, üretim yaparak, binek sürerek veya savaşarak ilerleme başlatabilirsin.");

    // CATEGORY_BADGES
    public static string CatBadgeGather => global::AdvancedLevelHUD.Locale.Get("HASAT VE TOPLAMA");
    public static string CatBadgeCraft => global::AdvancedLevelHUD.Locale.Get("ÜRETİM VE ATÖLYE");
    public static string CatBadgeWeapon => global::AdvancedLevelHUD.Locale.Get("SİLAH USTALIĞI");
    public static string CatBadgeSpell => global::AdvancedLevelHUD.Locale.Get("BÜYÜ EKOLÜ");
    public static string CatBadgeForm => global::AdvancedLevelHUD.Locale.Get("FORM VE SÜVARİ");

    // MINI_TRACKER
    public static string TrackerHeader => global::AdvancedLevelHUD.Locale.Get("USTALIK");
    public static string TrackerEmptyHint => global::AdvancedLevelHUD.Locale.Get("Takipte dal yok.");
    public static string TrackerLevelFormat => global::AdvancedLevelHUD.Locale.Get("SV {0}");
    public const string TrackerXpFormat = "{0:0}/{1:0} XP";
    public static string TrackerPercentFormat => global::AdvancedLevelHUD.Locale.Get("%{0:0}");
    public static string TrackerTooltipXpFormat => global::AdvancedLevelHUD.Locale.Get("Seviye {0}   ·   {1:0.#} / {2:0} XP (%{3:0.#})");

    // SETTINGS_VIEW
    public static string SettingsTitle => global::AdvancedLevelHUD.Locale.Get("ARAYÜZ VE HUD GÖRÜNÜM AYARLARI");
    public static string SettingsSubtitle => global::AdvancedLevelHUD.Locale.Get("Oyun ölçeğiyle canlı uyumlu. Ana ekran şeritlerini veya bu pencereyi sürükleyerek taşıyabilirsin.");

    public static string LabelHotkey => global::AdvancedLevelHUD.Locale.Get("Kodeks Açma / Kapama Tuşu");
    public static string HotkeyBindFormat => global::AdvancedLevelHUD.Locale.Get("[ {0} ]  ·  Değiştir");
    public static string HotkeyListening => global::AdvancedLevelHUD.Locale.Get("Bir Tuşa Bas... (ESC İptal)");

    public static string LabelTheme => global::AdvancedLevelHUD.Locale.Get("Arayüz Renk Teması");
    public static string ThemeCrimson => global::AdvancedLevelHUD.Locale.Get("Kızıl Gece");
    public static string ThemeGold => global::AdvancedLevelHUD.Locale.Get("Şampanya Altın");
    public static string ThemeFrost => global::AdvancedLevelHUD.Locale.Get("Buzul Çelik");
    public static string ThemeEmerald => global::AdvancedLevelHUD.Locale.Get("Zümrüt Gölge");

    public static string LabelUiScale => global::AdvancedLevelHUD.Locale.Get("Genel Arayüz Ölçeği");
    public static string LabelFontScale => global::AdvancedLevelHUD.Locale.Get("Yazı Boyutu Çarpanı");
    public static string LabelPanelOpacity => global::AdvancedLevelHUD.Locale.Get("Kodeks Pencere Yoğunluğu");
    public static string LabelTrackerOpacity => global::AdvancedLevelHUD.Locale.Get("Ana Ekran HUD Saydamlığı");

    public static string LabelTrackerSection => global::AdvancedLevelHUD.Locale.Get("ANA EKRAN CANLI USTALIK ŞERİTLERİ");
    public static string ToggleTrackerVisible => global::AdvancedLevelHUD.Locale.Get("Ana Ekran HUD Şeritleri Görünür");
    public static string ToggleAutoRecent => global::AdvancedLevelHUD.Locale.Get("Son XP Kazanılan Dalı Otomatik İzle");
    public static string ToggleTrackerSkills => global::AdvancedLevelHUD.Locale.Get("Şerit Altında Aktif Bonus Özetini Göster");
    public static string LabelTrackerRows => global::AdvancedLevelHUD.Locale.Get("Ekranda Gösterilecek Şerit Sayısı");

    public static string StateEnabled => global::AdvancedLevelHUD.Locale.Get("Açık");
    public static string StateDisabled => global::AdvancedLevelHUD.Locale.Get("Kapalı");

    public static string ButtonResetPositions => global::AdvancedLevelHUD.Locale.Get("Konumları Sıfırla");
    public static string ButtonResetDefaults => global::AdvancedLevelHUD.Locale.Get("Varsayılanlara Dön");

    // LOGS
    public static string HudLoaded => global::AdvancedLevelHUD.Locale.Get("AdvancedLevelHUD yüklendi. Kısayol: [{0}], Veri dizini: {1}");
    public static string HudCanvasCreated => global::AdvancedLevelHUD.Locale.Get("AdvancedLevelHUD Obsidian HUD katmanı oluşturuldu ({0}).");
    public static string HudWarning => global::AdvancedLevelHUD.Locale.Get("[{0}] çalışma uyarısı: {1}");
    public static string HudServerSkipped => global::AdvancedLevelHUD.Locale.Get("Sunucu süreci algılandı; istemci HUD arayüzü devre dışı bırakıldı.");
    public static string HudUnloaded => global::AdvancedLevelHUD.Locale.Get("AdvancedLevelHUD kapatıldı.");
}
