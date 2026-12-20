using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>RAFTAKİP → Raf Takip raf fişleri (Rafa Ürün Ekle, Raf Sayımı, Raflar Arası Transfer, Merkeze İade…) hataları.</summary>
    public static partial class WmsErrors
    {
        public static AppException ShelfProcessUnknownCode(string code) => new("WMS_SHELFPROC_001", $"'{code}' raf işlemi tanımlı değil.", (int)HttpStatusCode.BadRequest);
        public static AppException ShelfProcessNotFound => new("WMS_SHELFPROC_002", "Raf fişi bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ShelfProcessCompleted => new("WMS_SHELFPROC_003", "İşlem tamamlanmış; değiştirilemez.", (int)HttpStatusCode.Conflict);
        public static AppException ShelfProcessInvalid(string detail) => new("WMS_SHELFPROC_004", detail, (int)HttpStatusCode.BadRequest);
        public static AppException ShelfProcessHasLines => new("WMS_SHELFPROC_005", "Fişte satır var; depo, hedef depo ve \"Depo stoğuna işle\" değiştirilemez.", (int)HttpStatusCode.Conflict);
        public static AppException ShelfProcessNoLines => new("WMS_SHELFPROC_006", "İşlem tamamlanamaz: satır eklenmemiş.", (int)HttpStatusCode.Conflict);
        public static AppException ShelfProcessLineNotFound => new("WMS_SHELFPROC_007", "Satır bu fişte bulunamadı.", (int)HttpStatusCode.NotFound);
        public static AppException ShelfProcessShelfEmpty(string shelf) => new("WMS_SHELFPROC_008", $"'{shelf}' rafında ürün yok.", (int)HttpStatusCode.Conflict);
        public static AppException ShelfProcessNoShelfInWarehouse(string warehouse) =>
            new("WMS_SHELFPROC_009", $"{warehouse} deposunda raf kullanılmıyor; bu işlem raflı depoda yapılır (Depolar ekranında açılır).", (int)HttpStatusCode.BadRequest);
    }
}
