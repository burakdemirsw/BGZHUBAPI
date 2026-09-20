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

        // ── Depo ──
        public static AppException WarehouseCodeAlreadyExists => new("WMS_WAREHOUSE_002", "Bu depo kodu şirket içinde zaten kullanılıyor.", (int)HttpStatusCode.Conflict);
        public static AppException WarehouseHasStock => new("WMS_WAREHOUSE_003", "Depoda stok hareketi bulunduğu için silinemez.", (int)HttpStatusCode.Conflict);

        // ── Sipariş aktarımı (pazaryeri / website → WMS) ──
        public static AppException OrderImportInvalidRequest(string detail) => new("WMS_ORDERIMPORT_001", $"Sipariş aktarım isteği geçersiz: {detail}", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportProviderNotSupported(string provider) => new("WMS_ORDERIMPORT_002", $"'{provider}' sağlayıcısı için sipariş aktarımı desteklenmiyor.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportOrderNotFound(string provider, string orderNumber) => new("WMS_ORDERIMPORT_003", $"'{provider}' üzerinde '{orderNumber}' numaralı sipariş bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException OrderImportExtensionNotEnabled(string provider) => new("WMS_ORDERIMPORT_004", $"'{provider}' extension'ı şirket için aktif değil veya tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderImportSyncStateNotFound => new("WMS_ORDERIMPORT_005", "Senkronizasyon durumu bulunamadı.", (int)HttpStatusCode.NotFound);
    }
}
