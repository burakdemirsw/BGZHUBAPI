using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>Raf ekranındaki işlem: her okutma stok motoruna hemen yazılır.</summary>
    public enum WmsShelfOperationKind : byte
    {
        /// <summary>Rafa yerleştirme: depoda olup rafa konmamış ürün rafa konur (depo stoğu değişmez).</summary>
        PutAway = 1,

        /// <summary>Rafa ekleme: sayım fazlası / ilk sayım; depo stoğu da artar.</summary>
        Add = 2,

        /// <summary>Raftan çıkarma: sayım eksiği / fire; depo stoğu da azalır.</summary>
        Remove = 3,

        /// <summary>Raftan rafa taşıma (aynı depo).</summary>
        Transfer = 4
    }

    /// <summary>Okutulan rafın bilgisi ve içindeki ürünler.</summary>
    public sealed record WmsShelfLookupRequest(Guid CompanyId, string WarehouseCode, string Shelf);

    /// <summary>Okutulan barkodun ürünü ve depoda hangi raflarda durduğu.</summary>
    public sealed record WmsItemLocateRequest(Guid CompanyId, string WarehouseCode, string Barcode);

    /// <summary>
    /// Raf işlemi. <c>Shelf</c> işlemin rafıdır (taşımada çıkış rafı), <c>ToShelf</c> yalnız taşımada giriş rafı. Raf kodu ya da
    /// raf barkodu yazılabilir. <c>Quantity</c> okutulan barkodun adedidir (koli barkodunda barkodun içindeki adetle çarpılır).
    /// </summary>
    public sealed record WmsShelfOperationRequest(
        Guid CompanyId,
        string WarehouseCode,
        WmsShelfOperationKind Kind,
        string Shelf,
        string Barcode,
        int Quantity = 1)
    {
        public string? ToShelf { get; init; }

        public string? Note { get; init; }
    }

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

    /// <summary>Yazılan işlem: ürün, adet ve işlemden sonra raflardaki adet.</summary>
    public sealed record WmsShelfOperationResult(
        WmsShelfOperationKind Kind,
        WmsOperationItem Item,
        int Quantity,
        string ShelfCode,
        int ShelfQuantity,
        string? ToShelfCode,
        int? ToShelfQuantity);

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
