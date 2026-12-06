using System;
using System.Globalization;
using System.Text;

namespace AdvancedFollowers.Lexicon;

public static class Phrases
{
    // CULTURE
    public static CultureInfo Turkish => Locale.Culture;

    // PLUGIN_LIFECYCLE
    public static string ServerLoaded => global::AdvancedFollowers.Locale.Get("AdvancedFollowers sunucu motoru aktif (Ruh Mahzeni, Teçhizat Türü Etkileri, 24 Kan Kutsaması, Sinerji). Klasör: {0}");
    public static string ClientLoaded => global::AdvancedFollowers.Locale.Get("AdvancedFollowers V Rising arayüzü hazır. Çağır: [{0}] | Duruş: [{1}] | Odak: [{2}] | Mahzen: [{3}]");
    public static string ServerUnloaded => global::AdvancedFollowers.Locale.Get("AdvancedFollowers sunucu motoru kapatıldı. Kaydedilen oyuncu profili: {0}");
    public static string ClientHudCreated => global::AdvancedFollowers.Locale.Get("AdvancedFollowers V Rising ruh sunağı ve mahzen arayüzü oluşturuldu (Yazı tipi: {0}).");
    public static string PatchFailed => global::AdvancedFollowers.Locale.Get("AdvancedFollowers kanca hatası ({0}): {1}");
    public static string RuntimeWarn => global::AdvancedFollowers.Locale.Get("AdvancedFollowers çalışma uyarısı ({0}): {1}");
    public static string LocalServerSynced => global::AdvancedFollowers.Locale.Get("Yerel sunucu başlatılıyor; AdvancedFollowers eklenti eşitlemesi tamamlandı.");

    // CONFIG_DESCRIPTIONS
    public const string SecGeneral = "Genel";
    public const string SecCapture = "Yakalama";
    public const string SecProgression = "Gelişim";
    public const string SecBehavior = "Davranış";

    public static string DescEnabled => global::AdvancedFollowers.Locale.Get("AdvancedFollowers ruh havuzu ve takipçi sistemini etkinleştirir.");
    public static string DescMaxPool => global::AdvancedFollowers.Locale.Get("Oyuncunun ruh mahzeninde taşıyabileceği azami ruh sayısı.");
    public static string DescMobBaseChance => global::AdvancedFollowers.Locale.Get("Normal yaratıklar için taban ruh yakalama yüzdesi.");
    public static string DescMobStepChance => global::AdvancedFollowers.Locale.Get("Normal yaratıklarda her 5 seviyede bir eklenen yakalama yüzdesi.");
    public static string DescVBloodBaseChance => global::AdvancedFollowers.Locale.Get("V-Kanı patronları için taban ruh yakalama yüzdesi.");
    public static string DescVBloodStepChance => global::AdvancedFollowers.Locale.Get("V-Kanı patronlarında her 5 seviyede bir eklenen yakalama yüzdesi.");
    public static string DescShinyChance => global::AdvancedFollowers.Locale.Get("Yakalanan bir ruhun Kadim (2 kutsamalı ve güçlendirilmiş) gelme yüzdesi.");
    public static string DescDefaultCaptureTargetMode => global::AdvancedFollowers.Locale.Get("Yeni profiller için varsayılan yakalama hedefi (0 = Tümü, 1 = Sadece V-Kanı, 2 = Sadece Normal).");
    public static string DescDefaultCaptureMinLevel => global::AdvancedFollowers.Locale.Get("Yeni profiller için yakalanacak yaratıklarda aranan varsayılan asgari seviye (1-100).");
    public static string DescDeathCooldown => global::AdvancedFollowers.Locale.Get("Savaşta ölen ruhun tekrar çağrılabilmesi için gereken bekleme süresi (saniye).");
    public static string DescDeathXpLossPercent => global::AdvancedFollowers.Locale.Get("Savaşta ölen ruhun mevcut seviye barından kaybedeceği azami XP yüzdesi (seviye düşürmez).");
    public static string DescSummonDismissCooldown => global::AdvancedFollowers.Locale.Get("Ruh çağırma ve geri gönderme işlemleri arasındaki bekleme süresi (saniye).");
    public static string DescLeashMeters => global::AdvancedFollowers.Locale.Get("Aktif ruh oyuncudan bu mesafeden (metre) fazla uzaklaşırsa oyuncunun yanına ışınlanır.");
    public static string DescOutCombatDelay => global::AdvancedFollowers.Locale.Get("Ruhun savaş dışı yenilenmeye başlaması için gereken çatışmasız süre (saniye).");
    public static string DescOutCombatRegen => global::AdvancedFollowers.Locale.Get("Savaş dışındayken saniye başına yenilenen azami can yüzdesi.");
    public static string DescMaxSpiritLevel => global::AdvancedFollowers.Locale.Get("Bir ruhun ulaşabileceği azami seviye sınırı.");
    public static string DescPrestigeMinLevel => global::AdvancedFollowers.Locale.Get("Bir ruhun Yükseliş (Prestij) yapabilmesi için gereken asgari seviye.");
    public static string DescDodgeEnabled => global::AdvancedFollowers.Locale.Get("Aktif ruhların mermi ve alan saldırılarından insan gibi kusurlu tepkilerle kaçınmasını sağlar.");
    public static string DescRangedKitingEnabled => global::AdvancedFollowers.Locale.Get("Menzilli ve büyücü ruhların yakın dövüşe girmek yerine ideal atış mesafesini koruyarak geri adım atmasını sağlar.");

    // CHAT_NOTIFICATIONS
    public static string PrefixTag => global::AdvancedFollowers.Locale.Get("<color=#d94858>[Ruh Mahzeni]</color> ");
    public static string MsgCapturedNormal => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> ruhu mahzenine mühürlendi! (Yuva #{1} | Sv.{2} | Kutsama: <color=#e4c37a>{3}</color>)");
    public static string MsgCapturedShiny => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>[KADİM RUH]</color> <color=#c785f5>{0}</color> mahzenine mühürlendi! (Yuva #{1} | +%15 Kudret | Kutsamalar: <color=#e4c37a>{2}</color>)");
    public static string MsgSummoned => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> (Sv.{1}) yanına çağrıldı. Duruş: <color=#e4c37a>{2}</color>.");
    public static string MsgDismissed => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> ruh mahzenine geri gönderildi.");
    public static string MsgActionCooldown => global::AdvancedFollowers.Locale.Get("Ruh çağırma ve geri gönderme mührü dinlenmede; <color=#e4c37a>{0}</color> sonra tekrar kullanabilirsin.");
    public static string MsgBatPhasedOut => global::AdvancedFollowers.Locale.Get("Yarasa formuna geçildi; <color=#f2ebe1>{0}</color> yere inene dek gölgeye çekildi.");
    public static string MsgBatPhasedIn => global::AdvancedFollowers.Locale.Get("Yere indin; <color=#f2ebe1>{0}</color> yeniden yanında belirdi.");
    public static string MsgPoolEmpty => global::AdvancedFollowers.Locale.Get("Ruh mahzeninde henüz hiçbir ruh yok. Yaratık avlayarak ruh yakalayabilirsin.");
    public static string MsgInvalidSlot => global::AdvancedFollowers.Locale.Get("Geçersiz ruh yuvası. Mahzeninde şu an {0}/{1} ruh var.");
    public static string MsgOnCooldown => global::AdvancedFollowers.Locale.Get("<color=#ff8585>{0}</color> savaşta düştü; tekrar çağırmak için <color=#e4c37a>{1} sn</color> beklemelisin.");
    public static string MsgSpiritLevelUp => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> seviye atladı! Yeni seviye: <color=#f2ebe1>Sv.{1}</color> (Savaş etkileri kuşandırılan teçhizat türünden gelir).");
    public static string MsgSpiritDied => global::AdvancedFollowers.Locale.Get("<color=#e84a58>{0}</color> savaşta düştü! Kayıp: <color=#ff9e9e>{1}</color> | {2} sn dinlenmede.");
    public static string MsgStanceChanged => global::AdvancedFollowers.Locale.Get("Ruh savaş duruşu değiştirildi: <color=#e4c37a>{0}</color> ({1}).");
    public static string MsgFocusLocked => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> hedefe kilitlendi: <color=#e84a58>{1}</color>!");
    public static string MsgFocusPassiveWarn => global::AdvancedFollowers.Locale.Get("Ruh şu an Pasif (Ateşkes) duruşunda; odak saldırısı için duruşu Saldırgan veya Savunmacı yap.");
    public static string MsgFocusNotFound => global::AdvancedFollowers.Locale.Get("İmlecin yakınında saldırılabilir düşman bulunamadı.");
    public static string MsgNoActiveSpirit => global::AdvancedFollowers.Locale.Get("Şu an çağrılmış aktif bir ruhun yok.");
    public static string MsgLockedCannotDelete => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> kilitli olduğu için silinemez veya kurban edilemez. Önce kilidi aç.");
    public static string MsgDeleted => global::AdvancedFollowers.Locale.Get("<color=#ff9e9e>{0}</color> ruh mahzeninden silindi; kalan ruhlar sırayı doldurdu.");
    public static string MsgLockToggled => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> kilit durumu: <color=#e4c37a>{1}</color>.");
    public static string MsgRenamed => global::AdvancedFollowers.Locale.Get("Yuva #{0} ruhunun yeni adı: <color=#f2ebe1>{1}</color>.");
    public static string MsgFuseSameSlot => global::AdvancedFollowers.Locale.Get("Bir ruh kendi kendisine özümsetilemez; farklı bir kaynak yuva seç.");
    public static string MsgSpiritAlreadyMaxLevel => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> zaten azami seviyeye (<color=#f2ebe1>Sv.{1}</color>) ulaştı.");
    public static string MsgFused => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> özümsendi! <color=#f2ebe1>{1}</color> ruhuna <color=#e4c37a>+{2} XP</color> aktarıldı.");
    public static string MsgPrestigeLowLevel => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> yükseliş için en az <color=#e4c37a>Sv.{1}</color> olmalı (Şu an: Sv.{2}).");
    public static string MsgPrestigeMaxed => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> zaten azami yükseliş kademesinde ({1} yıldız).");
    public static string MsgPrestiged => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>[YÜKSELİŞ]</color> <color=#f2ebe1>{0}</color> {1}. Yükseliş Yıldızına ulaştı! Kalıcı güç ve kutsama etkisi arttı.");
    public static string MsgBonusYield => global::AdvancedFollowers.Locale.Get("+{0} {1} (Ruh Kutsaması)");
    public static string MsgBonusEssence => global::AdvancedFollowers.Locale.Get("Ruh ganimeti: +{0} {1}");
    public static string MsgItemEquipped => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> ruhuna <color=#e4c37a>{1}</color> kuşandırıldı ({2}).");
    public static string MsgItemUnequipped => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>{0}</color> çıkarılıp çantana aktarıldı ({1}).");
    public static string MsgAllItemsUnequipped => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> üzerindeki {1} ekipman çantana geri alındı.");
    public static string MsgNoEquippedItems => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> üzerinde çıkarılacak ekipman bulunmuyor.");
    public static string MsgItemBrokenCannotEquip => global::AdvancedFollowers.Locale.Get("<color=#ff8585>{0}</color> kırık durumda; ruha kuşandırmadan önce onarmalısın.");
    public static string MsgItemShatteredCannotEquip => global::AdvancedFollowers.Locale.Get("<color=#ff8585>{0}</color> parçalanmış bir kalıntı; önce Ata Ocağında dövmelisin.");
    public static string MsgItemNotFoundInBag => global::AdvancedFollowers.Locale.Get("Seçilen ekipman çantanda bulunamadı. Çantanı kontrol edip tekrar dene.");
    public static string MsgItemNotEquippable => global::AdvancedFollowers.Locale.Get("Bu eşya ruhlara kuşandırılamaz; silah, zırh, pelerin, başlık veya tılsım seç.");
    public static string MsgGearReturnedOnRemove => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> üzerindeki {1} ekipman korunarak çantana iade edildi.");

    // STANCE_LABELS
    public static string StanceAggressive => global::AdvancedFollowers.Locale.Get("Saldırgan");
    public static string StanceDefensive => global::AdvancedFollowers.Locale.Get("Savunmacı");
    public static string StancePassive => global::AdvancedFollowers.Locale.Get("Pasif");
    public static string StanceShortAgg => global::AdvancedFollowers.Locale.Get("SAL");
    public static string StanceShortDef => global::AdvancedFollowers.Locale.Get("SAV");
    public static string StanceShortPas => global::AdvancedFollowers.Locale.Get("PAS");
    public static string StanceDescAggressive => global::AdvancedFollowers.Locale.Get("Yakındaki düşmanlara ve sana saldıranlara atılır");
    public static string StanceDescDefensive => global::AdvancedFollowers.Locale.Get("Yalnızca senin vurduğun veya sana vuran hedeflere saldırır");
    public static string StanceDescPassive => global::AdvancedFollowers.Locale.Get("Hiçbir hedefe vurmaz; %100 kan büyülerken güvenlidir");

    // STAT_LABELS
    public static string StatAttack => global::AdvancedFollowers.Locale.Get("Saldırı Katkısı");
    public static string StatCrit => global::AdvancedFollowers.Locale.Get("Hasar Direnci");
    public static string StatSpeed => global::AdvancedFollowers.Locale.Get("Saldırı Temposu");
    public static string StatLeech => global::AdvancedFollowers.Locale.Get("Kritik Keskinlik");
    public static string StatHealth => global::AdvancedFollowers.Locale.Get("Dayanıklılık & Şifa");

    // ARCHETYPE_LABELS
    public static string ArchBeast => global::AdvancedFollowers.Locale.Get("Canavar");
    public static string ArchUndead => global::AdvancedFollowers.Locale.Get("Hortlak");
    public static string ArchHuman => global::AdvancedFollowers.Locale.Get("İnsan");
    public static string ArchDemon => global::AdvancedFollowers.Locale.Get("İblis");
    public static string ArchMechanical => global::AdvancedFollowers.Locale.Get("Mekanik");
    public static string ArchVBlood => global::AdvancedFollowers.Locale.Get("V-Kanı");
    public static string ArchSpirit => global::AdvancedFollowers.Locale.Get("Gezgin");

    // HUD_CHROME
    public static string HudBarTitle => global::AdvancedFollowers.Locale.Get("RUH MÜHRÜ");
    public static string BtnSummon => global::AdvancedFollowers.Locale.Get("Çağır");
    public static string BtnDismiss => global::AdvancedFollowers.Locale.Get("Geri Gönder");
    public static string BtnFocus => global::AdvancedFollowers.Locale.Get("Odak");
    public static string BtnPanel => global::AdvancedFollowers.Locale.Get("Mahzen");
    public static string BadgeShiny => global::AdvancedFollowers.Locale.Get("KDM");
    public static string BadgeVBlood => global::AdvancedFollowers.Locale.Get("VK");
    public static string BadgeLocked => global::AdvancedFollowers.Locale.Get("K");
    public static string EmptySlotLabel => global::AdvancedFollowers.Locale.Get("Boş");
    public static string DeadTimerSuffix => global::AdvancedFollowers.Locale.Get("sn");

    public static string PanelTitle => global::AdvancedFollowers.Locale.Get("RUH MAHZENİ");
    public static string PanelSubtitle => global::AdvancedFollowers.Locale.Get("Mühürlü Ruhlar ({0}/{1})   ·   Aktif Kan Sinerjisi: {2}");
    public static string HeaderSealReady => global::AdvancedFollowers.Locale.Get("Çağırma Mührü Hazır");
    public static string HeaderSealCooldown => global::AdvancedFollowers.Locale.Get("Mühür Dinlenmede: {0}");
    public static string TabRoster => global::AdvancedFollowers.Locale.Get("Ruh Künyesi");
    public static string TabInventory => global::AdvancedFollowers.Locale.Get("Kuşanım & Çanta");
    public static string TabSettings => global::AdvancedFollowers.Locale.Get("Ayarlar");
    public static string BtnClose => global::AdvancedFollowers.Locale.Get("Kapat");
    public static string BtnOpenInventory => global::AdvancedFollowers.Locale.Get("Kuşanım ({0}/8)");
    public static string SectionSynergies => global::AdvancedFollowers.Locale.Get("Kan Bağı Sinerjileri");
    public static string NoActiveSynergy => global::AdvancedFollowers.Locale.Get("Aynı soydan en az 2 ruh mahzende toplandığında kadim kan bağları uyanır.");
    public static string SectionStats => global::AdvancedFollowers.Locale.Get("Teçhizat Türü Dengesi ve Aktif Savaş Etkileri");
    public static string SectionBlessings => global::AdvancedFollowers.Locale.Get("Efendisine Aktarılan Kan Kutsamaları");
    public static string BtnLock => global::AdvancedFollowers.Locale.Get("Mühürle (Kilit)");
    public static string BtnUnlock => global::AdvancedFollowers.Locale.Get("Kilidi Çöz");
    public static string BtnRename => global::AdvancedFollowers.Locale.Get("Adını Değiştir");
    public static string BtnFuseOpen => global::AdvancedFollowers.Locale.Get("Ruh Özümse (%50 XP)");
    public static string BtnPrestige => global::AdvancedFollowers.Locale.Get("Yükseliş (Sv.{0})");
    public static string BtnDelete => global::AdvancedFollowers.Locale.Get("Ruhu Azat Et");
    public static string BtnDeleteConfirm => global::AdvancedFollowers.Locale.Get("Silmeyi Onayla!");
    public static string FuseNoneEligible => global::AdvancedFollowers.Locale.Get("Özümsenecek kilitsiz başka bir ruh bulunmuyor.");
    public static string EmptySelectionHint => global::AdvancedFollowers.Locale.Get("Soldaki mahzen yuvalarından bir ruh seç ya da avlanarak yeni ruhlar mühürle.");
    public static string RenameTypingHint => global::AdvancedFollowers.Locale.Get("Yeni adı yaz ([Enter] kaydet, [Esc] vazgeç): {0}_");

    // SPIRIT_INVENTORY_CHROME
    public static string InvSpiritEmpty => global::AdvancedFollowers.Locale.Get("Teçhizat kuşandırmak için önce avlanarak mahzene bir ruh mühürle.");
    public static string InvGearScoreBadge => global::AdvancedFollowers.Locale.Get("Kademe {0}");
    public static string InvBtnUnequipAll => global::AdvancedFollowers.Locale.Get("Tümünü Çıkar");
    public static string InvPaperdollTitle => global::AdvancedFollowers.Locale.Get("Ruh Teçhizat Sunağı");
    public static string InvBagTitle => global::AdvancedFollowers.Locale.Get("Vampir Çantasındaki Kuşanılabilir Teçhizatlar");
    public static string InvBagEmptyAll => global::AdvancedFollowers.Locale.Get("Çantanda kuşanılabilir silah, zırh, pelerin, başlık veya tılsım bulunmuyor.\nDövdüğün ya da ganimet olarak ele geçirdiğin eşyalar burada görünür.");
    public static string InvBagEmptyFiltered => global::AdvancedFollowers.Locale.Get("Çantanda seçili kategoriye uygun teçhizat bulunmuyor.");
    public static string InvSetNone => global::AdvancedFollowers.Locale.Get("Aktif zırh seti uyumu yok");
    public static string InvSetActive => global::AdvancedFollowers.Locale.Get("{0} ({1} Parça Set Uyumu)");
    public static string InvFilterAll => global::AdvancedFollowers.Locale.Get("Tümü");
    public static string InvFilterWeapon => global::AdvancedFollowers.Locale.Get("Silah");
    public static string InvFilterArmor => global::AdvancedFollowers.Locale.Get("Zırh");
    public static string InvFilterRing => global::AdvancedFollowers.Locale.Get("Tılsım");
    public static string InvFilterOther => global::AdvancedFollowers.Locale.Get("Pelerin & Baş");
    public static string InvInspectorIdleTitle => global::AdvancedFollowers.Locale.Get("Aktif Teçhizat Türü Etkileri ({0}/8 Yuva)");
    public static string InvInspectorEmptyGear => global::AdvancedFollowers.Locale.Get("Bu ruha henüz teçhizat kuşandırılmadı. Sağdaki çantadan silah, zırh veya tılsıma tıklayarak türe özgü savaş etkileri kazandırabilirsin.");
    public static string InvHintClickEquip => global::AdvancedFollowers.Locale.Get("Ruha kuşandırmak için sol tıkla");
    public static string InvHintClickSwap => global::AdvancedFollowers.Locale.Get("Sol tıkla -> Değiştirilecek: {0}");
    public static string InvHintClickUnequip => global::AdvancedFollowers.Locale.Get("Çantana geri almak için sol tıkla");
    public static string InvHintBroken => global::AdvancedFollowers.Locale.Get("Kırık teçhizat (Önce onarılmalı)");
    public static string InvDurabilityLabel => global::AdvancedFollowers.Locale.Get("Dayanıklılık: %{0}");
    public static string InvLegendaryTag => global::AdvancedFollowers.Locale.Get("Efsanevi");
    public static string InvTooltipGearLine => global::AdvancedFollowers.Locale.Get("Kademe {0} ({1}/8)  ·  Etki Gücü: %{2}  ·  Savunma: +%{3}");

    // EQUIP_SLOT_LABELS
    public static string SlotHeadgear => global::AdvancedFollowers.Locale.Get("Başlık");
    public static string SlotChest => global::AdvancedFollowers.Locale.Get("Göğüslük");
    public static string SlotLegs => global::AdvancedFollowers.Locale.Get("Dizlik");
    public static string SlotFootgear => global::AdvancedFollowers.Locale.Get("Çizme");
    public static string SlotCloak => global::AdvancedFollowers.Locale.Get("Pelerin");
    public static string SlotGloves => global::AdvancedFollowers.Locale.Get("Eldiven");
    public static string SlotWeapon => global::AdvancedFollowers.Locale.Get("Silah");
    public static string SlotMagicSource => global::AdvancedFollowers.Locale.Get("Tılsım / Yüzük");

    public static string TagHeadgear => global::AdvancedFollowers.Locale.Get("BAŞ");
    public static string TagChest => global::AdvancedFollowers.Locale.Get("GÖĞ");
    public static string TagLegs => global::AdvancedFollowers.Locale.Get("DİZ");
    public static string TagFootgear => global::AdvancedFollowers.Locale.Get("ÇİZ");
    public static string TagCloak => global::AdvancedFollowers.Locale.Get("PEL");
    public static string TagGloves => global::AdvancedFollowers.Locale.Get("ELD");
    public static string TagWeapon => global::AdvancedFollowers.Locale.Get("SİL");
    public static string TagMagicSource => global::AdvancedFollowers.Locale.Get("TIL");

    // GEAR_EFFECT_LABELS
    public static string GearEffectsPrefix => global::AdvancedFollowers.Locale.Get("Aktif Tür Etkileri (%{0} Kademe Gücü): ");
    public static string GearEffectsNone => global::AdvancedFollowers.Locale.Get("Aktif teçhizat türü etkisi yok - Silah, zırh, pelerin veya tılsım kuşandır.");

    // HUD_SETTINGS_LABELS
    public static string SetScale => global::AdvancedFollowers.Locale.Get("Ruh Mührü Dock Ölçeği");
    public static string SetOpacity => global::AdvancedFollowers.Locale.Get("Obsidyen Cam Saydamlığı");
    public static string SetOrientation => global::AdvancedFollowers.Locale.Get("Ruh Mührü Dock Dizilimi");
    public static string ValVertical => global::AdvancedFollowers.Locale.Get("Dikey Sütun");
    public static string ValHorizontal => global::AdvancedFollowers.Locale.Get("Yatay Bar");
    public static string SetShowKeyHints => global::AdvancedFollowers.Locale.Get("Kısayol Tuş Yazıları");
    public static string ValShown => global::AdvancedFollowers.Locale.Get("Göster");
    public static string ValHidden => global::AdvancedFollowers.Locale.Get("Gizle");
    public static string SetKeySummon => global::AdvancedFollowers.Locale.Get("Ruh Çağır / Geri Gönder Tuşu");
    public static string SetKeyStance => global::AdvancedFollowers.Locale.Get("Savaş Duruşu Değiştirme Tuşu");
    public static string SetKeyFocus => global::AdvancedFollowers.Locale.Get("Hedef Odaklama Tuşu");
    public static string SetKeyPanel => global::AdvancedFollowers.Locale.Get("Ruh Mahzeni Penceresi Tuşu");
    public static string SetPressAnyKey => global::AdvancedFollowers.Locale.Get("Yeni tuşa bas...");
    public static string SetSlotKeysHint => global::AdvancedFollowers.Locale.Get("Hızlı Seçim ve Çağırma: [Alt + 1..5] tuşlarıyla veya mühür yuvalarına çift tıklayarak ruhu anında çağırıp geri gönderebilirsin.");
    public static string SetResetPos => global::AdvancedFollowers.Locale.Get("Bar Konumunu Sıfırla");
    public static string SetHdrInterface => global::AdvancedFollowers.Locale.Get("ARAYÜZ VE KISAYOL AYARLARI");
    public static string SetHdrCapture => global::AdvancedFollowers.Locale.Get("RUH YAKALAMA FİLTRELERİ");
    public static string CapAutoLabel => global::AdvancedFollowers.Locale.Get("Otomatik Ruh Yakalama");
    public static string CapTargetLabel => global::AdvancedFollowers.Locale.Get("Hedef Türü Filtresi");
    public static string CapMinLevelLabel => global::AdvancedFollowers.Locale.Get("Asgari Yaratık Seviyesi");
    public static string CapPresetsLabel => global::AdvancedFollowers.Locale.Get("Hızlı Seviye Eşikleri");
    public static string CapVBloodBypassLabel => global::AdvancedFollowers.Locale.Get("V-Kanı Seviye İstisnası");
    public static string CapShinyOnlyLabel => global::AdvancedFollowers.Locale.Get("Kadim Ruh Filtresi");
    public static string CapNoDupLabel => global::AdvancedFollowers.Locale.Get("Aynı Tür Tekrarı");
    public static string CapResetBtn => global::AdvancedFollowers.Locale.Get("Yakalama Filtrelerini Sıfırla");

    // DUTIES_AND_CROSS_INTEGRATION
    public static string DutyIdle => global::AdvancedFollowers.Locale.Get("Beklemede");
    public static string DutyCastleWork => global::AdvancedFollowers.Locale.Get("Kale Görevi");
    public static string DutyWoodExp => global::AdvancedFollowers.Locale.Get("Orman Seferi");
    public static string DutyMineralExp => global::AdvancedFollowers.Locale.Get("Maden Seferi");
    public static string DutyHerbExp => global::AdvancedFollowers.Locale.Get("Bitki Seferi");
    public static string DutyEssenceExp => global::AdvancedFollowers.Locale.Get("Esans Seferi");
    public static string DutyActiveCombat => global::AdvancedFollowers.Locale.Get("Savaşta Aktif");
    public static string HeaderShardsAndCastle => global::AdvancedFollowers.Locale.Get("Kadim Öz: {0}/{1}  ·  Kale Hızı: +%{2:0.#}");
    public static string BtnDutyIdleFormat => global::AdvancedFollowers.Locale.Get("Görev: Beklemede (Ata)");
    public static string BtnDutyCastleFormat => global::AdvancedFollowers.Locale.Get("Görev: Kale (+%{0:0.#} Hız)");
    public static string BtnDutyExpFormat => global::AdvancedFollowers.Locale.Get("Görev: {0} (%{1})");
    public static string BtnEvolveToShiny => global::AdvancedFollowers.Locale.Get("Kadim Evrim ({0}/{1} Öz)");
    public static string BtnEmpowerShiny => global::AdvancedFollowers.Locale.Get("Kadim Güçlendir ({0}/{1} Öz)");
    public static string MsgDutyCannotWhileActive => global::AdvancedFollowers.Locale.Get("Şu an yanında savaşan aktif ruha mahzen görevi atanamaz; önce başka bir yuva seç veya ruhu geri gönder.");
    public static string MsgDutyCastleAssigned => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> <color=#e4c37a>Kale Görevine</color> atandı! Tüm üretim istasyonlarına <color=#e4c37a>+%{1:0.#}</color> hız kazandırıyor.");
    public static string MsgDutyExpeditionAssigned => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> <color=#6be3a2>{1}</color> için yola çıktı! Her 3 dakikada ganimet ve ruh XP'si toplayacak.");
    public static string MsgDutyCleared => global::AdvancedFollowers.Locale.Get("<color=#f2ebe1>{0}</color> mahzen görevinden alındı ve dinlenmeye çekildi.");
    public static string MsgExpeditionLootDelivered => global::AdvancedFollowers.Locale.Get("<color=#6be3a2>[Sefer Dönüşü]</color> <color=#f2ebe1>{0}</color> ({1}) ganimet getirdi: <color=#e4c37a>+{2}</color> ana kaynak ve <color=#e4c37a>+{3}</color> işlenmiş ganimet!");
    public static string MsgCrossBossReward => global::AdvancedFollowers.Locale.Get("<color=#e4c37a>[Boss Sinerjisi]</color> Ruhuna <color=#f2ebe1>+{0} XP</color> ve <color=#c785f5>+{1} Kadim Öz</color> aktarıldı! (Toplam Öz: {2}/{3})");
    public static string MsgEvolveNotEnoughShards => global::AdvancedFollowers.Locale.Get("Kadim Evrim için <color=#e4c37a>{1}</color> Kadim Öz gerekiyor (Şu an: {0}/{1}). V-Kanı veya İntikamcı bossları avlayarak kazanabilirsin.");
    public static string MsgEvolvedToShiny => global::AdvancedFollowers.Locale.Get("<color=#c785f5>[KADİM EVRİM]</color> <color=#f2ebe1>{0}</color> Kadim Öz ile uyandı ve kalıcı olarak <color=#e4c37a>[Kadim]</color> kademesine yükseldi!");
    public static string MsgShinyEmpowered => global::AdvancedFollowers.Locale.Get("<color=#c785f5>[KADİM GÜÇLENDİRME]</color> <color=#f2ebe1>{0}</color> Kadim Öz ile beslendi: <color=#e4c37a>+{1:0} XP</color> ve kalıcı nitelik artışı!");

    // TEXT_HELPERS
    public static string ToTurkishLower(string input)
    {
        return string.IsNullOrEmpty(input) ? string.Empty : input.ToLower(CultureInfo.GetCultureInfo("tr-TR"));
    }

    public static string NormalizeForMatch(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        string lower = input.Trim().ToLower(CultureInfo.GetCultureInfo("tr-TR"));
        var sb = new StringBuilder(lower.Length);
        for (int i = 0; i < lower.Length; i++)
        {
            char c = lower[i];
            sb.Append(c switch
            {
                'ç' => 'c',
                'ğ' => 'g',
                'ı' => 'i',
                'ö' => 'o',
                'ş' => 's',
                'ü' => 'u',
                _ => c
            });
        }

        return sb.ToString();
    }

    public static string SanitizeAsciiAndTurkish(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var sb = new StringBuilder(text.Length);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (char.IsLetterOrDigit(c) || c is ' ' or '-' or '\'' or '.' or '(' or ')' or '%')
                sb.Append(c);
        }

        return sb.ToString().Trim();
    }
}
