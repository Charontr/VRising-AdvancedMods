using System.Globalization;

namespace AdvancedAssist.Localization;

public static class Messages
{
    // CULTURE
    public static CultureInfo TurkishCulture => Locale.Culture;

    // PLUGIN_LOGS
    public static string ClientBootstrapReady => global::AdvancedAssist.Locale.Get("AdvancedAssist istemci köprüsü hazır. Yerel sunucu (VRisingServer) otomatik yapılandırıldı. Veri klasörü: {0}");
    public static string ClientBootstrapWarning => global::AdvancedAssist.Locale.Get("Yerel sunucu hazırlığında uyarı ({0}): {1}");
    public static string ServerLaunchIntercepted => global::AdvancedAssist.Locale.Get("Yerel sunucu başlatılıyor; BepInEx_Server ve AdvancedAssist otomatik bağlandı.");
    public static string ServerRecorderLoaded => global::AdvancedAssist.Locale.Get("AdvancedAssist otomatik veri kaydedici sunucuda aktif. Kayıt klasörü: {0}");
    public static string PluginUnloaded => global::AdvancedAssist.Locale.Get("AdvancedAssist kapatıldı. Toplam otomatik kaydedilen olay: {0}");
    public static string PatchFailed => global::AdvancedAssist.Locale.Get("Harmony yaması uygulanırken hata oluştu ({0}): {1}");
    public static string RecorderError => global::AdvancedAssist.Locale.Get("Veri yazıcı hatası ({0}): {1}");
    public static string BestiaryExported => global::AdvancedAssist.Locale.Get("AdvancedAssist birim ve yardımcı prefab atlası dışa aktarıldı: {0} birim, {1} yardımcı şablon ({2}).");

    // CONFIG_DESCRIPTIONS
    public const string CfgSectionGeneral = "Genel";
    public const string CfgSectionFilters = "Filtreler";
    public const string CfgSectionStorage = "Depolama";

    public static string CfgEnabledDesc => global::AdvancedAssist.Locale.Get("Otomatik veri kaydını etkinleştirir.");
    public static string CfgPlayerRelatedOnlyDesc => global::AdvancedAssist.Locale.Get("Yalnızca oyuncuyla ilişkili vuruş, kırma, öldürme, toplama ve envanter olaylarını kaydeder.");
    public static string CfgIncludeComponentDumpDesc => global::AdvancedAssist.Locale.Get("Her hedef varlığın sahip olduğu tüm ECS bileşen tiplerini olay kaydına ekler.");
    public static string CfgRecordAbilityCastsDesc => global::AdvancedAssist.Locale.Get("Silah savurma ve büyü kullanma başlangıç olaylarını kaydeder.");
    public static string CfgRecordInventoryChangesDesc => global::AdvancedAssist.Locale.Get("Envantere giren, çıkan ve taşınan tüm eşyaları kaydeder.");
    public static string CfgRecordBloodChangesDesc => global::AdvancedAssist.Locale.Get("Kan tüketimi ve kan değişimi olaylarını kaydeder.");
    public static string CfgRecordAllDestroysDesc => global::AdvancedAssist.Locale.Get("Mermi ve geçici efektler dâhil yok edilen tüm varlıkları kaydeder.");
    public static string CfgFlushIntervalSecondsDesc => global::AdvancedAssist.Locale.Get("Katalog özet dosyasının otomatik güncellenme aralığı (saniye). Oturum olayları anında diske yazılır.");
}
