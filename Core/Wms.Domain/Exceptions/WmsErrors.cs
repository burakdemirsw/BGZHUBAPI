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
        public static AppException ReturnClaimAlreadyExists => new("WMS_RETURNCLAIM_002", "Bu sipariş için zaten açık bir iade talebi var.", (int)HttpStatusCode.Conflict);
        public static AppException ReturnClaimNotAllowed => new("WMS_RETURNCLAIM_003", "Siparişin durumu iade talebine uygun değil.", (int)HttpStatusCode.BadRequest);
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

        // ── Sipariş aktarım ayarları (şirket + extension) ──
        public static AppException WmsOrderImportSettingAlreadyExists => new("WMS_ORDERIMPORTSETTING_002", "Bu şirket ve extension için ayar satırı zaten var.", (int)HttpStatusCode.Conflict);

        // ── WMS ayarları (kategori / tanım / şirket değeri) ──
        public static AppException WmsSettingValueInvalid(string settingKey, string detail) =>
            new("WMS_SETTING_001", $"'{settingKey}' ayarının değeri geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
    }
}
