using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>Paketleme masası: toplanmış emir, emir numarası ya da sepet barkoduyla açılır.</summary>
    public sealed record WmsPackingOpenRequest(Guid CompanyId, string PickingOrBasket);

    /// <summary>
    /// Paketleme okutması. Ürün, emirde ona ihtiyacı olan siparişe yazılır: önce <c>OrderId</c> (masada açık sipariş), sonra
    /// paketlenmesine başlanmış sipariş, sonra en az ürünü kalan sipariş. Sipariş tamamlanınca paketlendi olur ve stoktan düşer.
    /// </summary>
    public sealed record WmsPackScanRequest(Guid CompanyId, Guid PickingId, string Barcode, int Quantity = 1)
    {
        public Guid? OrderId { get; init; }
    }

    /// <summary>Siparişin bir ürünü: <c>RequiredQuantity</c> siparişte istenen, <c>PickedQuantity</c> bu emirde toplanan.</summary>
    public sealed record WmsPackingLine(WmsOperationItem Item, int RequiredQuantity, int PickedQuantity, int PackedQuantity);

    /// <summary>
    /// Emirdeki sipariş. <c>Slot</c> ayrıştırma gözü / ekrandaki büyük numaradır. <c>IsPacked</c> sipariş paketlendi;
    /// <c>IsPackable</c> bütün ürünleri toplandı (eksikli sipariş paketlenemez).
    /// </summary>
    public sealed record WmsPackingOrder(
        Guid OrderId,
        string OrderNumber,
        int Slot,
        string? SalesChannel,
        string? CustomerName,
        bool IsPacked,
        bool IsPackable,
        IReadOnlyList<WmsPackingLine> Lines);

    public sealed record WmsPackingSession(
        Guid PickingId,
        string PickingNumber,
        WmsPickingStatus Status,
        IReadOnlyList<WmsPackingOrder> Orders);

    /// <summary>Okutmanın sonucu: ürünün yazıldığı sipariş ve sipariş tamamlandıysa <c>IsOrderCompleted</c>.</summary>
    public sealed record WmsPackScanResult(
        WmsOperationItem Item,
        Guid OrderId,
        string OrderNumber,
        int Slot,
        bool IsOrderCompleted,
        WmsPackingSession Session);
}
