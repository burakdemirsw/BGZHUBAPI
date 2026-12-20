using System.Collections.Generic;
using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>
    /// WMS'e özel merkezi hata tanımları. Ana sistemin <see cref="AppErrors"/> kataloğu
    /// değiştirilmez; WMS hataları burada yaşar ve aynı <see cref="AppException"/> tipini kullanır,
    /// böylece ExceptionHandlingMiddleware bunları da standart ApiResponse'a çevirir.
    /// </summary>
    public static partial class WmsErrors
    {
        // Tablo başına "bulunamadı" hataları WmsErrors.Generated.cs içindedir (WmsXxxNotFound).
        // Buraya yalnızca iş kuralına özel hatalar yazılır.

        // ── Ortak ──
        public static AppException UserContextMissing => new("WMS_USER_001", "İşlemi yapan kullanıcı çözülemedi; WMS kayıtları kullanıcısız yazılamaz.", (int)HttpStatusCode.Unauthorized);

        // ── Depo ──
        public static AppException WarehouseCodeAlreadyExists => new("WMS_WAREHOUSE_002", "Bu depo kodu şirket içinde zaten kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException WarehouseHasStock => new("WMS_WAREHOUSE_003", "Depoda stok hareketi bulunduğu için silinemez.", (int)HttpStatusCode.Conflict);

        // ── İade talebi (müşteriye açık ekran) ──
        public static AppException ReturnClaimItemsRequired => new("WMS_RETURNCLAIM_001", "İade edilecek en az bir ürün seçilmelidir.", (int)HttpStatusCode.BadRequest);
        /// <summary>
        /// İade ürün satırı ve adet bazındadır: siparişin tüm adetleri iptal edilmemiş taleplere girmişse
        /// (talep açık, kabul ya da red olabilir) iade edilecek ürün kalmamıştır.
        /// </summary>
        public static AppException ReturnClaimAllItemsClaimed => new("WMS_RETURNCLAIM_002", "Bu siparişteki tüm ürünler için zaten iade talebi oluşturulmuş.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimNotAllowed => new("WMS_RETURNCLAIM_003", "Siparişin durumu iade talebine uygun değil.", (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Sipariş iade kuralına takıldı: mesaj, sipariş takip yanıtındaki <c>ReturnBlockReasons</c>
        /// gerekçeleridir (kapıda ödeme teslim edilmedi, süre doldu ...). Gerekçe yoksa genel mesaj döner.
        /// </summary>
        public static AppException ReturnClaimBlocked(IReadOnlyCollection<string> reasons) =>
            reasons.Count == 0
                ? ReturnClaimNotAllowed
                : new("WMS_RETURNCLAIM_003", string.Join(" ", reasons), (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimInvalidQuantity => new("WMS_RETURNCLAIM_004", "İade adedi sıfırdan büyük olmalıdır.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimCargoCompanyNotFound => new("WMS_RETURNCLAIM_005", "Seçilen kargo şirketi iade gönderimi için tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimNotFound => new("WMS_RETURNCLAIM_006", "İade talebi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ReturnClaimCancelled => new("WMS_RETURNCLAIM_007", "İptal edilmiş iade talebine kargo gönderisi açılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimCargoAlreadyExists => new("WMS_RETURNCLAIM_008", "Bu iade talebi için zaten açık bir kargo gönderisi var.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimCargoNotFound => new("WMS_RETURNCLAIM_009", "İade talebinin açık kargo gönderisi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ReturnClaimAlreadyDecided => new("WMS_RETURNCLAIM_011", "İade talebi zaten sonuçlandırılmış.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimDateRangeRequired => new("WMS_RETURNCLAIM_012", "Talep numarası verilmediğinde başlangıç ve bitiş tarihi zorunludur.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimCargoCustomerNoMissing => new("WMS_RETURNCLAIM_010", "İade gönderisi açılamaz: şirketin kargo firmasındaki müşteri numarası (anlaşmalı gönderi no) tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimAlreadyCancelled => new("WMS_RETURNCLAIM_013", "İade talebi zaten iptal edilmiş.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimHasOpenCargo => new("WMS_RETURNCLAIM_014", "Açık kargo gönderisi olan iade talebi silinemez; önce talebi iptal edin.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimLineNotInOrder => new("WMS_RETURNCLAIM_015", "İade edilmek istenen ürün bu siparişte bulunamadı.", (int)HttpStatusCode.BadRequest);

        /// <summary>
        /// Satırın kalan iade adedi aşıldı: aynı adet daha önce bir talebe girmiş (talebin sonucu fark etmez).
        /// Kalan 0 ise ürünün tamamı için talep oluşturulmuştur.
        /// </summary>
        public static AppException ReturnClaimQuantityExceeded(string? productName, int returnableQuantity)
        {
            var product = string.IsNullOrWhiteSpace(productName) ? "Seçilen ürün" : $"'{productName}'";
            var message = returnableQuantity > 0
                ? $"{product} için en fazla {returnableQuantity} adet iade talebi oluşturulabilir."
                : $"{product} için daha önce iade talebi oluşturulmuş.";

            return new("WMS_RETURNCLAIM_016", message, (int)HttpStatusCode.Conflict);
        }

        public static AppException ReturnClaimOrderBusy => new("WMS_RETURNCLAIM_017", "Bu sipariş için başka bir iade talebi işleniyor. Lütfen biraz sonra tekrar deneyin.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimCardRefundNotAllowed => new("WMS_RETURNCLAIM_018", "Bu siparişin iadesi karta yapılamaz; iade tutarı banka hesabınıza aktarılır. Lütfen IBAN bilgilerinizi girin.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimIbanRequired => new("WMS_RETURNCLAIM_019", "Banka hesabına iade için geçerli bir IBAN ve hesap sahibi girilmelidir.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimReportRangeInvalid(int maxDays) => new("WMS_RETURNCLAIM_020", $"Başlangıç tarihi bitişten sonra olamaz ve aralık en fazla {maxDays} gün olabilir.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimExchangeVariantRequired(string? productName) => new("WMS_RETURNCLAIM_021", $"{ProductOrDefault(productName)} için yerine istediğiniz beden / rengi seçin.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimExchangeVariantUnavailable(string? productName) => new("WMS_RETURNCLAIM_022", $"{ProductOrDefault(productName)} için seçilen beden / renk artık stokta yok. Lütfen başka bir seçenek seçin.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimPhotoRequired(string? productName) => new("WMS_RETURNCLAIM_023", $"{ProductOrDefault(productName)} için en az bir fotoğraf eklemelisiniz.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimPhotoInvalid(int maxCount, int maxMegabytes) => new("WMS_RETURNCLAIM_024", $"Fotoğraf okunamadı. Ürün başına en fazla {maxCount} fotoğraf (JPEG, PNG ya da WebP, en fazla {maxMegabytes} MB) ekleyebilirsiniz.", (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimSiteActionInProgress => new("WMS_RETURNCLAIM_025", "Bu talep için sitede kayıt açma işlemi sürüyor. Birkaç dakika sonra sayfayı yenileyip tekrar bakın.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimNotApproved => new("WMS_RETURNCLAIM_026", "Önce iade talebi onaylanmalı.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimExchangeOrderInvalid(string reason) => new("WMS_RETURNCLAIM_027", reason, (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimGiftVoucherInvalid(string reason) => new("WMS_RETURNCLAIM_028", reason, (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimPolicyInvalid(string reason) => new("WMS_RETURNCLAIM_029", reason, (int)HttpStatusCode.BadRequest);
        public static AppException ReturnClaimListRangeInvalid => new("WMS_RETURNCLAIM_030", "Başlangıç tarihi bitiş tarihinden sonra olamaz.", (int)HttpStatusCode.BadRequest);

        /// <summary>Ürün şirketin iade edilemeyen ürünleri arasında (Ayarlar → İade Talebi).</summary>
        public static AppException ReturnClaimProductExcluded(string? productName) =>
            new("WMS_RETURNCLAIM_031", $"{ProductOrDefault(productName)} iade edilemeyen ürünlerden olduğu için iade talebine eklenemez.", (int)HttpStatusCode.BadRequest);

        private static string ProductOrDefault(string? productName) => string.IsNullOrWhiteSpace(productName) ? "Ürün" : $"\"{productName.Trim()}\"";

        // ── Sipariş aktarımı (pazaryeri / website → WMS) ──
        public static AppException OrderImportInvalidRequest(string detail) => new("WMS_ORDERIMPORT_001", $"Sipariş aktarım isteği geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportProviderNotSupported(string provider) => new("WMS_ORDERIMPORT_002", $"'{provider}' sağlayıcısı için sipariş aktarımı desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportOrderNotFound(string provider, string orderNumber) => new("WMS_ORDERIMPORT_003", $"'{provider}' üzerinde '{orderNumber}' numaralı sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderImportExtensionNotEnabled(string provider) => new("WMS_ORDERIMPORT_004", $"'{provider}' extension'ı şirket için aktif değil veya tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportSyncStateNotFound => new("WMS_ORDERIMPORT_005", "Senkronizasyon durumu bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderImportOrderSkipped(string reason) => new("WMS_ORDERIMPORT_006", $"Sipariş aktarılmadı: {reason}", (int)HttpStatusCode.BadRequest);

        // ── Ürün aktarımı (website / pazaryeri → WMS katalog) ──
        public static AppException ItemImportInvalidRequest(string detail) => new("WMS_ITEMIMPORT_001", $"Ürün aktarım isteği geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException ItemImportProviderNotSupported(string provider) => new("WMS_ITEMIMPORT_002", $"'{provider}' sağlayıcısı için ürün aktarımı desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException ItemImportItemNotFound(string provider, string key) => new("WMS_ITEMIMPORT_003", $"'{provider}' üzerinde '{key}' ile eşleşen ürün bulunamadı.", (int)HttpStatusCode.NotFound);

        // ── Müşteri paneli ayarları ──
        public static AppException OrderTrackingPanelSettingInvalid(string message) =>
            new("WMS_PANELSETTING_001", message, (int)HttpStatusCode.BadRequest);

        /// <summary>Ayarın tanım satırı yok ya da pasif: değer kaydedilse de müşteri sayfasında kullanılmaz.</summary>
        public static AppException OrderTrackingPanelSettingUndefined(string label) =>
            new("WMS_PANELSETTING_002", $"\"{label}\" ayarı henüz kullanıma açılmamış; değişiklikler kaydedilmedi.", (int)HttpStatusCode.Conflict);

        // ── Müşteri sayfasının kullanım verileri ──
        public static AppException OrderTrackingUsageRangeInvalid(int maxDays) =>
            new("WMS_USAGE_001", $"Başlangıç tarihi bitişten sonra olamaz ve dönem en fazla {maxDays} gün olabilir.", (int)HttpStatusCode.BadRequest);

        // ── Sipariş aktarım ayarları (şirket + extension) ──
        public static AppException WmsOrderImportSettingAlreadyExists => new("WMS_ORDERIMPORTSETTING_002", "Bu şirket ve extension için ayar satırı zaten var.", (int)HttpStatusCode.Conflict);

        // ── Stok motoru ──
        public static AppException StockInvalidRequest(string detail) => new("WMS_STOCK_002", $"Stok hareketi geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException StockWarehouseNotFound(string warehouseCode) => new("WMS_STOCK_003", $"'{warehouseCode}' deposu tanımlı değil ya da pasif.", (int)HttpStatusCode.BadRequest);
        public static AppException StockShelfNotFound(string warehouseCode, string shelfCode) => new("WMS_STOCK_004", $"'{warehouseCode}' deposunda '{shelfCode}' rafı tanımlı değil ya da pasif.", (int)HttpStatusCode.BadRequest);

        /// <summary>Çıkış eldeki stoğu geçiyor; <c>place</c> depo ya da raftır (ör. "1-0-1 deposunda", "A-01-02 rafında").</summary>
        public static AppException StockInsufficient(string item, string place, int available, int requested) =>
            new("WMS_STOCK_005", $"{item} için {place} yeterli stok yok: {available} adet var, {requested} adet isteniyor.", (int)HttpStatusCode.Conflict);

        // ── Depo işlemleri (raf, toplama, paketleme) ──
        public static AppException OperationInvalidRequest(string detail) => new("WMS_OPERATION_001", detail, (int)HttpStatusCode.BadRequest);
        public static AppException OperationShelfNotFound(string shelf) => new("WMS_OPERATION_002", $"'{shelf}' rafı bu depoda tanımlı değil ya da pasif.", (int)HttpStatusCode.NotFound);
        public static AppException OperationBarcodeNotFound(string barcode) => new("WMS_OPERATION_003", $"'{barcode}' barkodu ürünlerde yok.", (int)HttpStatusCode.NotFound);
        public static AppException PickingNotFound => new("WMS_OPERATION_004", "Toplama emri bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException PickingClosed => new("WMS_OPERATION_005", "Toplama emri bitmiş ya da iptal edilmiş; değiştirilemez.", (int)HttpStatusCode.Conflict);
        public static AppException PickingOrdersUnavailable(string orders) =>
            new("WMS_OPERATION_006", $"Bu siparişler toplanamaz (başka emirde, stoğu yetmiyor ya da kapanmış): {orders}", (int)HttpStatusCode.Conflict);
        public static AppException PickingItemNotNeeded(string item) => new("WMS_OPERATION_007", $"{item} bu emirde toplanacak ürünlerde yok ya da hepsi toplandı.", (int)HttpStatusCode.Conflict);
        public static AppException PickingHasPickedItems => new("WMS_OPERATION_008", "Emirde toplanmış ürün var; iptal edilemez. Emri bitirip eksikleri bildirin.", (int)HttpStatusCode.Conflict);
        public static AppException PickingHasOpenLines(int count) => new("WMS_OPERATION_009", $"Toplanmamış {count} satır var. Toplayın ya da \"Bulunamadı\" bildirin.", (int)HttpStatusCode.Conflict);
        public static AppException PackingNotReady => new("WMS_OPERATION_010", "Emrin toplaması bitmedi; paketleme toplama bitince yapılır.", (int)HttpStatusCode.Conflict);
        public static AppException PackingItemNotNeeded(string item) => new("WMS_OPERATION_011", $"{item} bu emirde paketlenmeyi bekleyen bir siparişte yok.", (int)HttpStatusCode.Conflict);

        // ── Depo işlemleri: stok ekleme / çıkarma ve depolar arası transfer fişleri (iç fiş, WmsInnerHeaders) ──
        public static AppException InnerDocumentInvalidRequest(string detail) => new("WMS_INNERDOC_001", detail, (int)HttpStatusCode.BadRequest);
        public static AppException InnerDocumentNotFound => new("WMS_INNERDOC_002", "Fiş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException InnerProcessUnavailable(string code) => new("WMS_INNERDOC_003", $"'{code}' işlem tipi bu fişte kullanılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException InnerItemNotFound(string text) => new("WMS_INNERDOC_004", $"'{text}' ile eşleşen ürün bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException InnerVariantNotFound(string item) => new("WMS_INNERDOC_005", $"{item}: bu renk / beden ürünün varyantlarında yok.", (int)HttpStatusCode.BadRequest);

        // ── Ürün ve sipariş aktarımını açma / kapatma (RAFTAKİP → Ayarlar) ──
        public static AppException TransferStoreNotFound => new("WMS_TRANSFER_001", "Bu mağazadan aktarım yapılamaz: bağlantı kapatılmış ya da silinmiş olabilir.", (int)HttpStatusCode.NotFound);
        public static AppException TransferStoreNotReady(string store) =>
            new("WMS_TRANSFER_002", $"{store} bağlantısının testi geçmedi. Önce Eklentiler'den bağlantıyı test edin.", (int)HttpStatusCode.Conflict);
        public static AppException TransferNotEnabled(string store) => new("WMS_TRANSFER_003", $"{store} için bu aktarım kapalı; önce açın.", (int)HttpStatusCode.Conflict);
        public static AppException TransferServiceStopped => new("WMS_TRANSFER_004", "Aktarım servisi şu an durdurulmuş. Servis açılınca aktarım kendiliğinden başlar.", (int)HttpStatusCode.Conflict);

        // ── WMS ayarları (kategori / tanım / şirket değeri) ──
        public static AppException WmsSettingValueInvalid(string settingKey, string detail) =>
            new("WMS_SETTING_001", $"'{settingKey}' ayarının değeri geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
    }
}
