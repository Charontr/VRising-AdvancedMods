using System.Globalization;

namespace AdvancedBosses.Lexicon;

public static class Phrases
{
    // LOCALE
    public static CultureInfo Turkish => Locale.Culture;

    // LOG_MESSAGES
    public static string ClientLoaded => global::AdvancedBosses.Locale.Get("AdvancedBosses istemci köprüsü yüklendi; yerel sunucu eşitlemesi aktif.");
    public static string ServerLoaded => global::AdvancedBosses.Locale.Get("AdvancedBosses sunucu motoru yüklendi. Veri klasörü: {0}");
    public static string ServerUnloaded => global::AdvancedBosses.Locale.Get("AdvancedBosses kapatıldı.");
    public static string LocalServerSynced => global::AdvancedBosses.Locale.Get("AdvancedBosses.dll yerel sunucu eklenti klasörüne kopyalandı.");
    public static string PatchFailed => global::AdvancedBosses.Locale.Get("Yama uygulanamadı ({0}): {1}");
    public static string RuntimeWarn => global::AdvancedBosses.Locale.Get("Çalışma zamanı uyarısı ({0}): {1}");
    public static string DropPoolReady => global::AdvancedBosses.Locale.Get("Boss ve Mini-Boss ganimet havuzu hazırlandı: {0} eşya.");
    public static string NemesisPromoted => global::AdvancedBosses.Locale.Get("İntikamcı terfisi: {0} (Kademe {1}, Sv.{2}).");
    public static string NemesisSlain => global::AdvancedBosses.Locale.Get("İntikamcı yaratık alt edildi (Kademe {0}, Sv.{1}); intikam ganimeti bırakıldı.");
}
