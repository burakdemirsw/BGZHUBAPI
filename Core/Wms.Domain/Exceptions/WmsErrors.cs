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
    }
}
