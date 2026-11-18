using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>Siparişin iade talebinden bağımsız kargo gönderisi (dbo.WmsOrderShipments) hataları.</summary>
    public static partial class WmsErrors
    {
        public static AppException OrderShipmentOrderCancelled => new("WMS_ORDERSHIPMENT_001", "İptal edilmiş siparişe kargo gönderisi açılamaz.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderShipmentCargoCompanyNotFound => new("WMS_ORDERSHIPMENT_002", "Seçilen kargo firması şirketin kargo tanımlarında aktif değil.", (int)HttpStatusCode.BadRequest);
        public static AppException OrderShipmentRecipientMissing => new("WMS_ORDERSHIPMENT_003", "Siparişin teslimat adresi veya telefonu eksik; kargo gönderisi açılamaz.", (int)HttpStatusCode.BadRequest);
    }
}
