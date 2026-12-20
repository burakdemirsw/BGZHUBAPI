using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>WmsPickings.Status.</summary>
    public enum WmsPickingStatus : byte
    {
        Created = 0,
        Assigned = 1,
        Started = 2,
        Done = 3,
        Partial = 4,
        Cancelled = 9
    }

    /// <summary>WmsPickingLines.Status.</summary>
    public enum WmsPickingLineStatus : byte
    {
        Waiting = 0,
        Partial = 1,
        Done = 2,
        NotFound = 3
    }

    /// <summary>Toplamaya hazır siparişler (deponun açık, toplanmamış siparişleri; stoğu yetenler işaretli).</summary>
    public sealed record WmsPickableOrdersRequest(Guid CompanyId, string WarehouseCode)
    {
        /// <summary>Satış kanalı (Trendyol, site...) süzgeci; boşsa hepsi.</summary>
        public string? SalesChannel { get; init; }
    }

    /// <summary>
    /// Toplanacak sipariş. <c>IsInStock</c>: bütün ürünleri raflarda var (açık emirlerde ayrılanlar düşülerek; acil sipariş önce
    /// sayılır). <c>Reason</c> toplanamayan siparişin nedenidir (stok yok, ürün eşleşmedi).
    /// </summary>
    public sealed record WmsPickableOrder(
        Guid OrderId,
        string OrderNumber,
        DateOnly OrderDate,
        string? SalesChannel,
        string? CustomerName,
        DateTime? AgreedDeliveryDate,
        int LineCount,
        int Quantity,
        bool IsInStock,
        string? Reason);

    public sealed record WmsPickableOrdersResponse(IReadOnlyList<WmsPickableOrder> Orders, IReadOnlyList<string> SalesChannels);

    /// <summary>Seçilen siparişlerden toplama emri açar. Stoğu yetmeyen sipariş emre girmez, istek reddedilir.</summary>
    public sealed record WmsCreatePickingRequest(Guid CompanyId, string WarehouseCode, IReadOnlyList<Guid> OrderIds)
    {
        public Guid? AssignedUserId { get; init; }

        /// <summary>Büyük önce toplanır.</summary>
        public int Priority { get; init; }

        public string? Description { get; init; }
    }

    /// <summary>Emri bir toplayıcıya verir; <c>UserId</c> boşsa atama kaldırılır.</summary>
    public sealed record WmsAssignPickingRequest(Guid CompanyId, Guid PickingId, Guid? UserId);

    /// <summary>Tek emir üzerinde işlem (iptal, bitirme, detay).</summary>
    public sealed record WmsPickingActionRequest(Guid CompanyId, Guid PickingId);

    /// <summary>
    /// Emir listesi. <c>IsActive</c> doğruysa bekleyen / atanan / toplanan emirler, yanlışsa bitmiş / iptal emirler
    /// (<c>FromDate</c>'ten sonra açılanlar, en çok 500). <c>OnlyMine</c> yalnız isteyene atanmış emirler.
    /// </summary>
    public sealed record WmsPickingListRequest(Guid CompanyId, bool IsActive = true)
    {
        public string? WarehouseCode { get; init; }

        public bool OnlyMine { get; init; }

        public DateTime? FromDate { get; init; }
    }

    public sealed record WmsPickingSummary(
        Guid Id,
        string PickingNumber,
        string WarehouseCode,
        WmsPickingStatus Status,
        int Priority,
        Guid? AssignedUserId,
        int OrderCount,
        int RequestedQuantity,
        int PickedQuantity,
        int MissingQuantity,
        string? Description,
        DateTime CreatedDate,
        DateTime? StartedDate,
        DateTime? CompletedDate);

    /// <summary>
    /// Emrin satırı (toplama rotası sırasıyla). <c>Slot</c> siparişin emirdeki sırasıdır: ayrıştırma rafındaki gözü ve paketlemede
    /// gösterilen numaradır.
    /// </summary>
    public sealed record WmsPickingLineView(
        Guid Id,
        Guid? OrderId,
        string? OrderNumber,
        int Slot,
        WmsOperationItem Item,
        string? ShelfCode,
        int? PickSequence,
        int RequestedQuantity,
        int PickedQuantity,
        WmsPickingLineStatus Status,
        string? BasketCode);

    public sealed record WmsPickingDetail(WmsPickingSummary Picking, IReadOnlyList<WmsPickingLineView> Lines);

    /// <summary>
    /// Toplama okutması: raf (kod / barkod) + ürün barkodu. Ürün sepete alınır, raftan düşer. <c>BasketCode</c> okutulan sepettir
    /// (isteğe bağlı).
    /// </summary>
    public sealed record WmsPickScanRequest(Guid CompanyId, Guid PickingId, string Shelf, string Barcode, int Quantity = 1)
    {
        public string? BasketCode { get; init; }
    }

    /// <summary>Okutmanın sonucu: güncellenen emir ve satırlar.</summary>
    public sealed record WmsPickScanResult(WmsOperationItem Item, int Quantity, string ShelfCode, WmsPickingDetail Picking);

    /// <summary>Satırın kalanı rafta bulunamadı.</summary>
    public sealed record WmsPickMissingRequest(Guid CompanyId, Guid PickingId, Guid PickingLineId);
}
