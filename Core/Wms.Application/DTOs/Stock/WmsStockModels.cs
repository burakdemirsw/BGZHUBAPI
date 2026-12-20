using System;
using System.Collections.Generic;
using Wms.Domain.Enums;

namespace Wms.Application.DTOs.Stock
{
    /// <summary>
    /// Depo stoğunu değiştiren hareket (mal kabul, sevk, iade kabul, depolar arası transfer, sayım farkı). Her satır hareket
    /// kaydına (WmsStock) ve depo stoğuna (WmsWarehouseStock) yazılır; satırda raf verilirse raf hareketi (WmsShelfTransactions)
    /// ve raf stoğu (WmsShelfStock) da aynı işlemde değişir. Depolar arası transfer iki satırdır: çıkış deposundan
    /// <see cref="WmsStockTransType.Out"/>, giriş deposuna <see cref="WmsStockPostLine.FromWarehouseCode"/>'lu
    /// <see cref="WmsStockTransType.In"/>.
    /// </summary>
    /// <remarks>
    /// <c>ProcessCode</c> hareketin türü (<see cref="WmsStockProcessCodes"/>), <c>ApplicationCode</c> / <c>ApplicationId</c>
    /// hareketi doğuran belgenin türü (<see cref="WmsApplicationCodes"/>) ve kimliğidir (irsaliye, fatura, sayım…).
    /// </remarks>
    public sealed record WmsStockPostRequest(
        Guid CompanyId,
        string ProcessCode,
        string ApplicationCode,
        Guid? ApplicationId,
        IReadOnlyList<WmsStockPostLine> Lines)
    {
        public string? DocumentNumber { get; init; }

        /// <summary>Belgenin tarihi (Türkiye saati); boşsa hareketin anı.</summary>
        public DateTime? DocumentDate { get; init; }

        public bool IsReturn { get; init; }

        /// <summary>Mal kabulde tedarikçi, sevkte müşteri.</summary>
        public byte? CurrAccTypeCode { get; init; }

        public string? CurrAccCode { get; init; }

        /// <summary>Hareketi iç fiş yazdıysa iç fişin kodu.</summary>
        public string? InnerProcessCode { get; init; }

        /// <summary>Raf hareketinin kaynağı (sipariş, iade, sayım, elle); raflı satır yoksa kullanılmaz.</summary>
        public WmsShelfReferenceType? ShelfReferenceType { get; init; }

        /// <summary>
        /// Yalnız depo stoğu değişir, raflara bakılmaz (Depo İşlemleri fişleri): satırda raf verilemez, raflı depoda çıkış rafsız
        /// stoğa değil depo stoğunun tamamına bakar. Raf stoğu Raf Takip işlemleriyle düzeltilir.
        /// </summary>
        public bool WarehouseOnly { get; init; }
    }

    /// <summary>Hareketin bir satırı: <c>Direction</c> depoya giriş ya da depodan çıkış, <c>Quantity</c> sıfırdan büyük adettir.</summary>
    public sealed record WmsStockPostLine(
        WmsStockTransType Direction,
        string WarehouseCode,
        string ItemCode,
        int Quantity)
    {
        public string? ColorCode { get; init; }

        public string? ItemDim1Code { get; init; }

        public string? BatchCode { get; init; }

        /// <summary>Verilirse raf stoğu da değişir (girişte rafa konur, çıkışta raftan alınır).</summary>
        public string? ShelfCode { get; init; }

        /// <summary>Okutulan barkod (raf hareketinde saklanır).</summary>
        public string? Barcode { get; init; }

        /// <summary>Depolar arası transferin giriş satırında çıkış deposu.</summary>
        public string? FromWarehouseCode { get; init; }

        public string? LineDescription { get; init; }
    }

    /// <summary>
    /// Depo stoğunu değiştirmeyen raf hareketi: rafa yerleştirme (rafsız stoktan rafa), raftan alma (toplama sepetine ya da
    /// rafsız stoğa) ve raftan rafa taşıma. Hepsi aynı depodadır; depolar arası transfer <see cref="WmsStockPostRequest"/>'tir.
    /// </summary>
    public sealed record WmsShelfMoveRequest(
        Guid CompanyId,
        string WarehouseCode,
        IReadOnlyList<WmsShelfMoveLine> Lines)
    {
        public WmsShelfReferenceType? ReferenceType { get; init; }

        public Guid? ReferenceId { get; init; }

        public Guid? PickingId { get; init; }

        public string? Note { get; init; }
    }

    /// <summary>
    /// Yalnız <see cref="ToShelfCode"/>: rafa yerleştirme. Yalnız <see cref="FromShelfCode"/>: raftan alma. İkisi: raftan rafa.
    /// </summary>
    public sealed record WmsShelfMoveLine(string ItemCode, int Quantity)
    {
        public string? FromShelfCode { get; init; }

        public string? ToShelfCode { get; init; }

        public string? ColorCode { get; init; }

        public string? ItemDim1Code { get; init; }

        public string? BatchCode { get; init; }

        public string? Barcode { get; init; }

        /// <summary>Raftan alınan ürünün konduğu toplama sepeti.</summary>
        public string? BasketCode { get; init; }

        public Guid? PickingLineId { get; init; }
    }

    /// <summary>Yazılan hareket kayıtları.</summary>
    public sealed record WmsStockPostResult(IReadOnlyList<Guid> StockIds, IReadOnlyList<Guid> ShelfTransactionIds);
}
