using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>Okutulan rafın bilgisi ve içindeki ürünler.</summary>
    public sealed record WmsShelfLookupRequest(Guid CompanyId, string WarehouseCode, string Shelf);

    /// <summary>Okutulan barkodun ürünü ve depoda hangi raflarda durduğu.</summary>
    public sealed record WmsItemLocateRequest(Guid CompanyId, string WarehouseCode, string Barcode);

    /// <summary>Ürünün kısa bilgisi (ekranda gösterilen).</summary>
    public sealed record WmsOperationItem(
        string ItemCode,
        string? ColorCode,
        string? ItemDim1Code,
        string? ItemDescription,
        string? Barcode,
        string? ImageUrl);

    /// <summary>Raftaki bir ürün ve adedi.</summary>
    public sealed record WmsShelfItemQuantity(WmsOperationItem Item, int Quantity);

    public sealed record WmsShelfLookupResponse(
        string ShelfCode,
        string ShelfBarcode,
        string? ShelfDescription,
        string? Zone,
        int? PickSequence,
        IReadOnlyList<WmsShelfItemQuantity> Items);

    /// <summary>Ürünün bir raftaki adedi.</summary>
    public sealed record WmsItemShelfQuantity(string ShelfCode, string? Zone, int? PickSequence, int Quantity);

    /// <summary>
    /// Ürünün depodaki yeri: <c>WarehouseQuantity</c> depo stoğu, <c>UnshelvedQuantity</c> rafa konmamış kısmı,
    /// <c>ReservedQuantity</c> açık toplama emirlerinde toplanmayı bekleyen kısmı.
    /// </summary>
    public sealed record WmsItemLocateResponse(
        WmsOperationItem Item,
        int WarehouseQuantity,
        int UnshelvedQuantity,
        int ReservedQuantity,
        IReadOnlyList<WmsItemShelfQuantity> Shelves);

    /// <summary>Toplu raf tanımı: verilen raflardan olmayanlar açılır, var olanlar atlanır.</summary>
    public sealed record WmsBulkShelfRequest(Guid CompanyId, string WarehouseCode, IReadOnlyList<WmsBulkShelfLine> Shelves);

    /// <summary>
    /// Açılacak raf. <c>ShelfBarcode</c> boşsa raf kodu barkod olur. <c>PickSequence</c> toplama rotasındaki sırasıdır
    /// (küçük önce); boşsa listedeki sırayla deponun en büyük sırasından devam eder.
    /// </summary>
    public sealed record WmsBulkShelfLine(string ShelfCode)
    {
        public string? ShelfBarcode { get; init; }

        public string? ShelfDescription { get; init; }

        public string? Zone { get; init; }

        public string? Aisle { get; init; }

        public string? Bay { get; init; }

        public string? ShelfLevel { get; init; }

        public int? PickSequence { get; init; }
    }

    public sealed record WmsBulkShelfResult(int CreatedCount, IReadOnlyList<string> SkippedShelfCodes);
}
