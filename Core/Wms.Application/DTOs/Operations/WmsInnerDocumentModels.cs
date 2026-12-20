using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>
    /// İç fişin türü (WmsInnerHeaders.TransTypeCode, Nebim bsTransType): Depo İşlemleri menüsünün üç ekranı.
    /// </summary>
    public enum WmsInnerTransType : byte
    {
        /// <summary>Depoya giriş: Stok Ekle.</summary>
        In = 1,

        /// <summary>Depodan çıkış: Stok Çıkart.</summary>
        Out = 2,

        /// <summary>Depolar arası transfer.</summary>
        Transfer = 3
    }

    /// <summary>WmsInnerHeaders.Status (CreateWmsDatabase.sql ile aynı).</summary>
    public enum WmsInnerStatus : byte
    {
        Draft = 0,
        Completed = 1,
        TransferApproved = 2,
        Cancelled = 9
    }

    /// <summary>Fişte seçilebilecek aktif depolar; <c>UseShelf</c> açıksa satırda raf verilebilir.</summary>
    public sealed record WmsInnerWarehousesRequest(Guid CompanyId);

    public sealed record WmsInnerWarehouseOption(string WarehouseCode, string WarehouseDescription, bool UseShelf, bool IsDefault);

    /// <summary>Fişte seçilebilecek işlem tipleri (stoğu değiştiren, aktif; set birleştirme / çözme hariç).</summary>
    public sealed record WmsInnerProcessesRequest(Guid CompanyId, WmsInnerTransType TransType);

    public sealed record WmsInnerProcessOption(string InnerProcessCode, string Description);

    /// <summary>
    /// Fişe eklenecek ürünün aranması: önce barkod, sonra ürün kodu, yoksa koddan / addan arama. <c>WarehouseCode</c> stoğun
    /// gösterileceği depodur (çıkışta ve transferde çıkış deposu).
    /// </summary>
    public sealed record WmsInnerItemFindRequest(Guid CompanyId, string WarehouseCode, string Text);

    /// <summary>Aramanın nasıl eşleştiği.</summary>
    public enum WmsInnerItemMatch : byte
    {
        /// <summary>Barkod: tek varyant, <c>Multiplier</c> barkodun içindeki adet (koli).</summary>
        Barcode = 1,

        /// <summary>Ürün kodu: ürünün bütün varyantları.</summary>
        ItemCode = 2,

        /// <summary>Tam eşleşme yok: kodunda ya da adında aranan geçen ürünler (en çok 20); biri seçilip kodla yeniden aranır.</summary>
        Search = 3
    }

    /// <summary>
    /// Varyant ve depodaki stoğu: <c>WarehouseQuantity</c> depo stoğu, <c>UnshelvedQuantity</c> raflı depoda rafa konmamış kısmı
    /// (raf vermeden yapılan çıkış buradan düşer).
    /// </summary>
    public sealed record WmsInnerVariantStock(WmsOperationItem Item, int WarehouseQuantity, int UnshelvedQuantity);

    public sealed record WmsInnerItemOption(string ItemCode, string? ItemDescription, string? ImageUrl);

    public sealed record WmsInnerItemFindResponse(
        WmsInnerItemMatch Match,
        int Multiplier,
        IReadOnlyList<WmsInnerVariantStock> Variants,
        IReadOnlyList<WmsInnerItemOption> Items);

    /// <summary>
    /// Yeni fiş. Kaydedilince tamamlanmış olur ve stoğa hemen yazılır (stok motoru, aynı işlemde): girişte depoya eklenir,
    /// çıkışta düşülür, transferde çıkış deposundan düşülüp giriş deposuna eklenir. Stok yetmeyen satır olursa hiçbiri yazılmaz.
    /// <c>TransType</c>'ı uç belirler (her türün kendi menü yetkisi vardır).
    /// </summary>
    public sealed record WmsInnerDocumentCreateRequest(
        Guid CompanyId,
        WmsInnerTransType TransType,
        string InnerProcessCode,
        string WarehouseCode,
        IReadOnlyList<WmsInnerDocumentLineRequest> Lines)
    {
        /// <summary>Yalnız transferde: giriş deposu.</summary>
        public string? ToWarehouseCode { get; init; }

        /// <summary>Fiş tarihi; boşsa bugün. İleri tarih verilemez.</summary>
        public DateOnly? DocumentDate { get; init; }

        public string? Description { get; init; }
    }

    /// <summary>
    /// Fiş satırı: ürün + renk + beden ve adet (koli barkodunda çarpılmış adet). <c>ShelfCode</c> raflı depoda isteğe bağlıdır:
    /// girişte ürünün konduğu, çıkışta ve transferde alındığı raf; verilmezse rafa konmamış stoğa eklenir / ondan düşülür.
    /// <c>ToShelfCode</c> yalnız transferde, giriş deposundaki raftır. Raf kodu ya da raf barkodu yazılabilir.
    /// </summary>
    public sealed record WmsInnerDocumentLineRequest(string ItemCode, int Quantity)
    {
        public string? ColorCode { get; init; }

        public string? ItemDim1Code { get; init; }

        public string? Barcode { get; init; }

        public string? ShelfCode { get; init; }

        public string? ToShelfCode { get; init; }

        public string? LineDescription { get; init; }
    }

    /// <summary>Türün fişleri (en yeni önce, en çok 500). <c>WarehouseCode</c> çıkış ya da giriş deposu; <c>FromDate</c> boşsa son 90 gün.</summary>
    public sealed record WmsInnerDocumentListRequest(Guid CompanyId, WmsInnerTransType TransType)
    {
        public string? WarehouseCode { get; init; }

        public DateOnly? FromDate { get; init; }
    }

    public sealed record WmsInnerDocumentSummary(
        Guid Id,
        string InnerNumber,
        WmsInnerTransType TransType,
        string InnerProcessCode,
        string? InnerProcessDescription,
        WmsInnerStatus Status,
        DateOnly DocumentDate,
        string WarehouseCode,
        string? WarehouseDescription,
        string? ToWarehouseCode,
        string? ToWarehouseDescription,
        string? Description,
        int LineCount,
        int TotalQuantity,
        string? CreatedUserName,
        DateTime CreatedDate);

    /// <summary>Fişin detayı; fiş istenen türde değilse bulunamadı sayılır.</summary>
    public sealed record WmsInnerDocumentActionRequest(Guid CompanyId, Guid InnerHeaderId)
    {
        public WmsInnerTransType? TransType { get; init; }
    }

    public sealed record WmsInnerDocumentLineView(int SortOrder, WmsOperationItem Item, int Quantity, string? UsedBarcode, string? LineDescription);

    /// <summary>Fişin raf hareketi: <c>FromShelfCode</c> ürünün alındığı, <c>ToShelfCode</c> konduğu raf.</summary>
    public sealed record WmsInnerShelfMovement(WmsOperationItem Item, string WarehouseCode, string? FromShelfCode, string? ToShelfCode, int Quantity);

    public sealed record WmsInnerDocumentDetail(
        WmsInnerDocumentSummary Document,
        IReadOnlyList<WmsInnerDocumentLineView> Lines,
        IReadOnlyList<WmsInnerShelfMovement> ShelfMovements);
}
