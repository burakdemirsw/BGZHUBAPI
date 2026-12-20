namespace Api.Common;

/// <summary>
/// Kaydetme yetkisi ekranın menüsüne bağlı uçların menü adresleri (<c>dbo.Menus.Url</c>); menünün adresi değişirse burada da
/// değiştirilir, yoksa ekranda kimse kayıt yapamaz (<see cref="MenuAccessRequiredAttribute"/>).
/// </summary>
public static class MenuUrls
{
    /// <summary>Sipariş Takip &amp; İade → Ayarlar.</summary>
    public const string OrderTrackingSettings = "/otp/settings";

    /// <summary>Akıllı Uyarılar → Ayarlar (uygulamayı açma, izlenen siteler, ürün listesi).</summary>
    public const string SmartAlertSettings = "/smart-alerts/settings";

    /// <summary>Akıllı Uyarılar → Otomasyonlar (otomasyonlar ve yakaladıkları olaylar, yani gerçekleşen uyarılar).</summary>
    public const string SmartAlerts = "/smart-alerts";

    /// <summary>Akıllı Uyarılar → Ürün Grupları (otomasyonda seçilen, adlandırılmış ürün grupları).</summary>
    public const string SmartAlertProductGroups = "/smart-alerts/product-groups";

    /// <summary>Sepet Hatırlatma → Hatırlatmalar (gönderilen, bekleyen ve gönderilmeyen SMS'ler).</summary>
    public const string CartReminder = "/cart-reminder";

    /// <summary>Sepet Hatırlatma → Ayarlar (site, SMS terminali, gönderim kuralları, hediye çeki, SMS metni, durum).</summary>
    public const string CartReminderSettings = "/cart-reminder/settings";

    /// <summary>E-Ticaret SMS → Ayarlar.</summary>
    public const string OrderSmsSettings = "/order-sms/settings";

    /// <summary>E-Ticaret SMS → Gönderim Kayıtları.</summary>
    public const string OrderSmsMessages = "/order-sms/messages";

    /// <summary>E-Ticaret SMS → Raporlar.</summary>
    public const string OrderSmsReports = "/order-sms/reports";

    /// <summary>Sipariş Takip &amp; İade → İade Talepleri.</summary>
    public const string OrderTrackingClaims = "/otp/claims";

    /// <summary>Sipariş Takip &amp; İade → Raporlar.</summary>
    public const string OrderTrackingReports = "/otp/reports";

    /// <summary>Sipariş Takip &amp; İade → Sipariş Bağlantıları.</summary>
    public const string OrderTrackingLinks = "/otp/order-links";

    /// <summary>Sipariş Takip &amp; İade → Kargo Gönderileri.</summary>
    public const string OrderTrackingShipments = "/otp/order-shipments";

    /// <summary>Soru &amp; Cevap Merkezi'nin soruları (gizli menü; kanalı kimin göreceği bu menünün rol eşleşmesinden gelir).</summary>
    public const string MarketplaceQuestions = "/marketplace-questions";

    /// <summary>Soru &amp; Cevap Merkezi → Raporlar.</summary>
    public const string MarketplaceQuestionReports = "/marketplace-questions/reports";

    /// <summary>Soru &amp; Cevap Merkezi → Ayarlar.</summary>
    public const string MarketplaceQuestionSettings = "/marketplace-questions/settings";

    /// <summary>Sohbetler (bütün kanalların mesajları).</summary>
    public const string Conversations = "/conversations";

    /// <summary>Web Sitesi AI Asistanı'nın site sohbetleri (gizli menü; kanalı kimin göreceği bu menünün rol eşleşmesinden gelir).</summary>
    public const string StorefrontConversations = "/storefront/conversations";

    /// <summary>Web Sitesi AI Asistanı → Siparişler (taslaklar, sitedeki sepetler ve iptaller sekmeleriyle).</summary>
    public const string StorefrontOrders = "/storefront/orders";

    /// <summary>Web Sitesi AI Asistanı → Haber Bekleyenler (stok / fiyat haberi istekleri ve raporu).</summary>
    public const string StorefrontProductAlerts = "/storefront/product-alerts";

    /// <summary>Web Sitesi AI Asistanı → Talepler (sohbetten bırakılan teklif, demo ve görüşme talepleri).</summary>
    public const string StorefrontLeads = "/storefront/leads";

    /// <summary>Web Sitesi AI Asistanı → Müşteriler.</summary>
    public const string StorefrontCustomers = "/storefront/customers";

    /// <summary>Web Sitesi AI Asistanı → Ürünler.</summary>
    public const string StorefrontProducts = "/storefront/products";

    /// <summary>Web Sitesi AI Asistanı → Ayarlar.</summary>
    public const string StorefrontSettings = "/storefront/settings";

    /// <summary>Web Sitesi AI Asistanı → Raporlar (AI / temsilci payı, yanıt süresi, mesai dışı, trafik, kazanç).</summary>
    public const string StorefrontReports = "/storefront/reports";

    /// <summary>Sosyal Medya AI Asistanı → Ayarlar.</summary>
    public const string SocialAssistantSettings = "/social-assistant/settings";

    /// <summary>
    /// Sosyal Medya AI Asistanı'nın sosyal medya mesajları (gizli menü; Instagram kanalını kimin göreceği bu menünün rol
    /// eşleşmesinden gelir).
    /// </summary>
    public const string SocialAssistantConversations = "/social-assistant/conversations";

    /// <summary>AI Sohbet → Ayarlar.</summary>
    public const string AiChatSettings = "/ai-chat/settings";

    /// <summary>AI Sohbet → Ayarlar → Eklentiler (gizli menü; Nebim hazırlığı kartı bu bölümdedir).</summary>
    public const string AiChatExtensions = "/ai-chat/extensions";

    /// <summary>AI Sohbet → Kurulum Sihirbazı (gizli menü; eklenti adımında Nebim hazırlığı kartı da vardır).</summary>
    public const string AiChatSetup = "/ai-chat/setup";

    /// <summary>AI Sohbet → Özel Sorgular (AI'ın Nebim için yazdığı, kaydedilen SQL sorguları).</summary>
    public const string AiChatCustomQueries = "/ai-chat/custom-queries";

    /// <summary>Bütün uygulamaların bildirim ayarları (gizli menü).</summary>
    public const string NotificationSettings = "/settings/notifications";

    /// <summary>Abonelik ve Kredi.</summary>
    public const string Subscription = "/subscription";

    /// <summary>Eklenti Ayarları (şirketin eklentilerinin bağlantı bilgileri; "Instagram ile bağlan").</summary>
    public const string ExtensionSettings = "/admin/company-extension-settings";

    /// <summary>AI Kullanımı.</summary>
    public const string AiUsage = "/ai-usage";

    /// <summary>Sürüm Notları (uygulamanın ve API'nin değişiklikleri).</summary>
    public const string ReleaseNotes = "/release-notes";

    /// <summary>RAFTAKİP (WMS) → Cari Hesaplar (müşteri, tedarikçi, mağaza...).</summary>
    public const string WmsCurrAcc = "/wms/curr-acc";

    /// <summary>RAFTAKİP (WMS) → Ürünler → Ürün Listesi (liste, yeni ürün, ürün detayı ve sekmeleri).</summary>
    public const string WmsItems = "/wms/items";

    /// <summary>RAFTAKİP (WMS) → Ürün Hiyerarşisi (seviye adları ve değerleri); ekranı RAFTAKİP Ayarları'nın bölümüdür, menüsü gizlidir.</summary>
    public const string WmsProductHierarchy = "/wms/product-hierarchy";

    /// <summary>RAFTAKİP (WMS) → Fiyat Tipleri (satış / liste fiyatı ...); ekranı RAFTAKİP Ayarları'nın bölümüdür, menüsü gizlidir.</summary>
    public const string WmsPriceTypes = "/wms/price-types";

    /// <summary>RAFTAKİP (WMS) → Benzerlik Tipleri (benzer ürün bağlarının tipleri); ekranı RAFTAKİP Ayarları'nın bölümüdür, menüsü gizlidir.</summary>
    public const string WmsItemSimilarityTypes = "/wms/item-similarity-types";

    /// <summary>RAFTAKİP (WMS) → Ürünler → Ürün Aktarımları (siteden gelen ürünlerin aktarım sonuçları).</summary>
    public const string WmsItemTransfers = "/wms/item-transfers";

    /// <summary>RAFTAKİP (WMS) → Siparişler.</summary>
    public const string WmsOrders = "/wms/orders";

    /// <summary>RAFTAKİP (WMS) → Depolar.</summary>
    public const string WmsWarehouses = "/wms/warehouses";

    /// <summary>RAFTAKİP (WMS) → Raflar (toplu raf tanımı).</summary>
    public const string WmsShelves = "/wms/shelves";

    /// <summary>
    /// RAFTAKİP (WMS) → Raf Takip: raf fişlerinin menüleri <c>/wms/shelf-processes/{Slug}</c>'dır (Slug:
    /// <c>WmsShelfProcessCatalog</c>). Fiş uçlarının yetkisi fişin işleminin menüsünden gelir (controller sorar).
    /// </summary>
    public const string WmsShelfProcessesPrefix = "/wms/shelf-processes";

    /// <summary>Raf Takip → Rafa Ürün Ekle.</summary>
    public const string WmsShelfAddToShelf = WmsShelfProcessesPrefix + "/add-to-shelf";

    /// <summary>Raf Takip → Raftan Ürün Çıkar.</summary>
    public const string WmsShelfRemoveFromShelf = WmsShelfProcessesPrefix + "/remove-from-shelf";

    /// <summary>Raf Takip → Raf Sayımı (Komple).</summary>
    public const string WmsShelfCount = WmsShelfProcessesPrefix + "/shelf-count";

    /// <summary>Raf Takip → Raf Sıfırla.</summary>
    public const string WmsShelfReset = WmsShelfProcessesPrefix + "/shelf-reset";

    /// <summary>Raf Takip → Raflar Arası Transfer.</summary>
    public const string WmsShelfTransfer = WmsShelfProcessesPrefix + "/shelf-transfer";

    /// <summary>Raf Takip → Raf Sayımı (Ürün Bazında).</summary>
    public const string WmsShelfItemCount = WmsShelfProcessesPrefix + "/item-count";

    /// <summary>Raf Takip → İptal/İade/Değişim Sipariş Yerleştirme.</summary>
    public const string WmsShelfReturnPutAway = WmsShelfProcessesPrefix + "/return-put-away";

    /// <summary>Raf Takip → Mağaza Depoları Arası Transfer.</summary>
    public const string WmsShelfStoreTransfer = WmsShelfProcessesPrefix + "/store-transfer";

    /// <summary>Raf Takip → Merkeze İade.</summary>
    public const string WmsShelfReturnToCenter = WmsShelfProcessesPrefix + "/return-to-center";

    /// <summary>Raf Takip → Mağaza Transfer İrsaliyesi.</summary>
    public const string WmsShelfStoreDispatch = WmsShelfProcessesPrefix + "/store-dispatch";

    /// <summary>RAFTAKİP (WMS) → Toplama Emirleri (emir açma, atama, iptal).</summary>
    public const string WmsPickings = "/wms/pickings";

    /// <summary>RAFTAKİP (WMS) → Toplama (toplayıcının okutma ekranı).</summary>
    public const string WmsPicking = "/wms/picking";

    /// <summary>RAFTAKİP (WMS) → Paketleme (paketleme masası).</summary>
    public const string WmsPacking = "/wms/packing";

    /// <summary>RAFTAKİP (WMS) → Depo İşlemleri → Stok Ekle (depoya giriş fişi).</summary>
    public const string WmsStockIn = "/wms/stock-in";

    /// <summary>RAFTAKİP (WMS) → Depo İşlemleri → Stok Çıkart (depodan çıkış fişi).</summary>
    public const string WmsStockOut = "/wms/stock-out";

    /// <summary>RAFTAKİP (WMS) → Depo İşlemleri → Depolar Arası Transfer.</summary>
    public const string WmsWarehouseTransfers = "/wms/warehouse-transfers";

    /// <summary>RAFTAKİP → WMS Ayarları → Ayarlar: şirketin ürün ve sipariş aktarımını açıp kapatması.</summary>
    public const string WmsSettings = "/wms/settings";
}
