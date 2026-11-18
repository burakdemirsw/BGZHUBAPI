using System;
using Wms.Domain.Entities.Common;

namespace Wms.Domain.Entities
{
    /// <summary>
    /// dbo.WmsOrderShipments — siparişin iade talebinden bağımsız kargo gönderisi
    /// (Migrations/Wms/2026-11-18/AddWmsOrderShipments.sql).
    /// </summary>
    public class WmsOrderShipment : WmsBaseEntity
    {
        public Guid CompanyId { get; set; }
        public string ExtensionCode { get; set; } = string.Empty;
        public string OrderNumber { get; set; } = string.Empty;
        public Guid CargoExtensionId { get; set; }
        public string ReferenceNumber { get; set; } = string.Empty;
        public string? TrackingNumber { get; set; }
        public string? TrackingUrl { get; set; }
        public byte PaymentType { get; set; }
        public bool IsCashOnDelivery { get; set; }
        public decimal CodAmount { get; set; }
        public int PieceCount { get; set; }
        public int Desi { get; set; }
        public int Kg { get; set; }
        public bool IsCancelled { get; set; }
        public DateTime? CancelledDate { get; set; }
        public string? CreatedIp { get; set; }
    }
}
