using System.Globalization;

namespace AdvancedLoot.Lexicon;

public static class Phrases
{
    // LOCALE
    public static CultureInfo Turkish => Locale.Culture;

    // LOG_MESSAGES
    public static string ClientLoaded => global::AdvancedLoot.Locale.Get("AdvancedLoot istemci köprüsü yüklendi; yerel sunucu eşitlemesi aktif.");
    public static string ServerLoaded => global::AdvancedLoot.Locale.Get("AdvancedLoot sunucu motoru yüklendi. Veri klasörü: {0}");
    public static string ServerUnloaded => global::AdvancedLoot.Locale.Get("AdvancedLoot kapatıldı; işlenen sandık kayıtları diske yazıldı ({0} kayıt).");
    public static string LocalServerSynced => global::AdvancedLoot.Locale.Get("AdvancedLoot.dll yerel sunucu eklenti klasörüne kopyalandı.");
    public static string PatchFailed => global::AdvancedLoot.Locale.Get("Yama uygulanamadı ({0}): {1}");
    public static string RuntimeWarn => global::AdvancedLoot.Locale.Get("Çalışma zamanı uyarısı ({0}): {1}");
    public static string CatalogReady => global::AdvancedLoot.Locale.Get("Bölgesel eşya havuzu oluşturuldu: {0} sınıflandırılmış eşya, {1} bölge poligonu.");
    public static string StartupScanComplete => global::AdvancedLoot.Locale.Get("Mevcut dünya sandığı taraması tamamlandı: {0} sandık dengelendi.");
}
