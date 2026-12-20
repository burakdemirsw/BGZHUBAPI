using System;
using System.Collections.Generic;
using System.Linq;

namespace Wms.Application.DTOs.Operations
{
    /// <summary>Raf fişinin satırı stoğa nasıl yazar.</summary>
    public enum WmsShelfProcessKind : byte
    {
        /// <summary>Satır ürünü rafa koyar (CI, OCI).</summary>
        ShelfIn = 1,

        /// <summary>Satır ürünü raftan alır (CO, CR).</summary>
        ShelfOut = 2,

        /// <summary>Satır ürünü raftan rafa taşır (ST); depo stoğu değişmez.</summary>
        ShelfTransfer = 3,

        /// <summary>Satır sayılan adettir; stok işlem tamamlanınca sayıma eşitlenir (C, CP).</summary>
        Count = 4,

        /// <summary>Satır ürünü raftan alır; işlem tamamlanınca depo stoğu hedef depoya geçer (SWT, S, SR).</summary>
        WarehouseTransfer = 5
    }

    /// <summary>Fişin seçilebilen depoları: hepsi, yalnız mağaza depoları (StoreCode dolu) ya da yalnız merkez depolar.</summary>
    public enum WmsShelfProcessWarehouseScope : byte
    {
        Any = 0,
        Store = 1,
        Office = 2
    }

    /// <summary>
    /// Raf işlemi (Raf Takip'teki işlem kodu ve menüsü). <c>Slug</c> menünün ve sayfanın adresidir
    /// (<c>/wms/shelf-processes/{Slug}</c>); yetki o menüden gelir.
    /// </summary>
    /// <param name="Code">Raf Takip'teki işlem kodu (CI, CO, C, CR, ST, CP, OCI, SWT, SR, S).</param>
    /// <param name="Slug">Menünün ve sayfanın adres parçası.</param>
    /// <param name="Name">Menüdeki adı.</param>
    /// <param name="Description">Ekranda işlemin ne yaptığını anlatan cümle.</param>
    /// <param name="Kind">Satırın stoğa nasıl yazdığı.</param>
    /// <param name="AllowsStockToggle">"Depo stoğuna işle" kullanıcıya açık mı; kapalıysa değer <paramref name="PostsWarehouseStock"/>'tur.</param>
    /// <param name="PostsWarehouseStock">"Depo stoğuna işle"nin varsayılanı (Raf Takip'teki "Nebim'e Gönder").</param>
    /// <param name="HasToShelf">Satırda hedef raf okutulur (Raflar Arası Transfer).</param>
    /// <param name="HasToWarehouse">Başlıkta hedef depo seçilir (depolar arası transferler).</param>
    /// <param name="OnlyWholeShelf">Ürün okutulmaz, raf okutulunca bütün ürünleri satır olur (Raf Sıfırla).</param>
    /// <param name="AllowsWholeShelf">Rafın bütün ürünleri tek düğmeyle eklenebilir (Raf Sıfırla, Raflar Arası Transfer'de "Rafı Taşı").</param>
    /// <param name="CountsWholeShelf">Sayımda okutulan rafın sayılmayan ürünleri sıfırlanır (Raf Sayımı (Komple)).</param>
    /// <param name="FromWarehouses">Seçilebilen depolar.</param>
    /// <param name="ToWarehouses">Seçilebilen hedef depolar (hedef depo varsa).</param>
    public sealed record WmsShelfProcessType(
        string Code,
        string Slug,
        string Name,
        string Description,
        WmsShelfProcessKind Kind,
        bool AllowsStockToggle,
        bool PostsWarehouseStock,
        bool HasToShelf,
        bool HasToWarehouse,
        bool OnlyWholeShelf,
        bool AllowsWholeShelf,
        bool CountsWholeShelf,
        WmsShelfProcessWarehouseScope FromWarehouses,
        WmsShelfProcessWarehouseScope ToWarehouses);

    /// <summary>
    /// RAFTAKİP → Raf Takip menüsünün işlemleri; kodlar ve adlar Raf Takip panelindekilerdir. Yeni raf işlemi buraya eklenir, menü
    /// kaydı <c>/wms/shelf-processes/{Slug}</c> adresiyle açılır; client sayfaları ve route'ları bu listeden kurulur.
    /// </summary>
    public static class WmsShelfProcessCatalog
    {
        public const string AddToShelf = "CI";
        public const string RemoveFromShelf = "CO";
        public const string ShelfCount = "C";
        public const string ItemCount = "CP";
        public const string ShelfReset = "CR";
        public const string ShelfTransfer = "ST";
        public const string ReturnPutAway = "OCI";
        public const string StoreTransfer = "SWT";
        public const string StoreDispatch = "S";
        public const string ReturnToCenter = "SR";

        private const WmsShelfProcessWarehouseScope Any = WmsShelfProcessWarehouseScope.Any;
        private const WmsShelfProcessWarehouseScope Store = WmsShelfProcessWarehouseScope.Store;
        private const WmsShelfProcessWarehouseScope Office = WmsShelfProcessWarehouseScope.Office;

        /// <summary>Menüdeki sırayla (Raf Takip'teki "Depo (Raf Takip)" menüsü).</summary>
        public static readonly IReadOnlyList<WmsShelfProcessType> All =
        [
            new(AddToShelf, "add-to-shelf", "Rafa Ürün Ekle",
                "Ürün okutularak rafa yerleştirilir. \"Depo stoğuna işle\" açıksa depo stoğu da artar (sayım fazlası); kapalıysa depoda rafa konmamış ürün rafa konur.",
                WmsShelfProcessKind.ShelfIn, true, true, false, false, false, false, false, Any, Any),
            new(RemoveFromShelf, "remove-from-shelf", "Raftan Ürün Çıkar",
                "Ürün okutularak raftan çıkarılır, raf stoğu anında düşer. \"Depo stoğuna işle\" açıksa depo stoğu da azalır (sayım eksiği, fire); kapalıysa ürün depoda rafa konmamış olarak kalır.",
                WmsShelfProcessKind.ShelfOut, true, true, false, false, false, false, false, Any, Any),
            new(ShelfCount, "shelf-count", "Raf Sayımı (Komple)",
                "Okutulan rafların tamamı sayılır. İşlem tamamlanınca raf stoğu sayıma eşitlenir; sayılan rafta okutulmayan ürünler sıfırlanır.",
                WmsShelfProcessKind.Count, true, true, false, false, false, false, true, Any, Any),
            new(ShelfReset, "shelf-reset", "Raf Sıfırla",
                "Okutulan rafın bütün ürünleri tek işlemle raftan çıkarılır. \"Depo stoğuna işle\" açıksa depo stoğu da azalır.",
                WmsShelfProcessKind.ShelfOut, true, true, false, false, true, true, false, Any, Any),
            new(ShelfTransfer, "shelf-transfer", "Raflar Arası Transfer",
                "Ürün bir raftan okutularak başka rafa taşınır; \"Rafı Taşı\" rafın bütün ürünlerini taşır. Depo stoğu değişmez.",
                WmsShelfProcessKind.ShelfTransfer, false, false, true, false, false, true, false, Any, Any),
            new(ItemCount, "item-count", "Raf Sayımı (Ürün Bazında)",
                "Rafın geri kalanına dokunmadan yalnız okutulan ürünler sayılır. İşlem tamamlanınca bu ürünlerin raf stoğu sayıma eşitlenir.",
                WmsShelfProcessKind.Count, true, true, false, false, false, false, false, Any, Any),
            new(ReturnPutAway, "return-put-away", "İptal/İade/Değişim Sipariş Yerleştirme",
                "İptal, iade ve değişimle dönen ürünler okutularak rafa yerleştirilir. Depo stoğu değişmez: ürün depoya iade kabulünde girmiştir.",
                WmsShelfProcessKind.ShelfIn, false, false, false, false, false, false, false, Any, Any),
            new(StoreTransfer, "store-transfer", "Mağaza Depoları Arası Transfer",
                "Ürünler raftan okutularak bir mağaza deposundan başka bir mağaza deposuna gönderilir. İşlem tamamlanınca depo stoğu hedef depoya geçer.",
                WmsShelfProcessKind.WarehouseTransfer, false, true, false, true, false, false, false, Store, Store),
            new(ReturnToCenter, "return-to-center", "Merkeze İade",
                "Mağaza rafındaki ürünler okutularak merkez depoya iade edilir. İşlem tamamlanınca depo stoğu merkez depoya geçer.",
                WmsShelfProcessKind.WarehouseTransfer, false, true, false, true, false, false, false, Store, Office),
            new(StoreDispatch, "store-dispatch", "Mağaza Transfer İrsaliyesi",
                "Merkez depodaki raflardan toplanan ürünler mağazaya sevk edilir. İşlem tamamlanınca depo stoğu mağaza deposuna geçer.",
                WmsShelfProcessKind.WarehouseTransfer, false, true, false, true, false, false, false, Office, Store),
        ];

        private static readonly Dictionary<string, WmsShelfProcessType> ByCode =
            All.ToDictionary(t => t.Code, StringComparer.OrdinalIgnoreCase);

        public static WmsShelfProcessType? Find(string? code) =>
            code is not null && ByCode.TryGetValue(code.Trim(), out var type) ? type : null;
    }

    /// <summary>Yalnız şirketi taşıyan istek (işlem listesi, depolar).</summary>
    public sealed record WmsShelfProcessCompanyRequest(Guid CompanyId);

    /// <summary>
    /// Fişte seçilebilen depo. <c>IsStore</c>: mağazaya bağlı depo (mağaza transferlerinde süzgeç); <c>UseShelf</c>: raflı depo
    /// (rafsız depoda yalnız depolar arası transfer yapılır, raf okutulmaz).
    /// </summary>
    public sealed record WmsShelfProcessWarehouseOption(string WarehouseCode, string Name, bool UseShelf, bool IsStore, bool IsDefault);

    /// <summary>Fiş listesi süzgeci. Tarihler Türkiye günüdür (oluşturulma); boşsa sınırsız.</summary>
    public sealed record WmsShelfProcessListRequest(Guid CompanyId, string ProcessCode)
    {
        public DateOnly? StartDate { get; init; }

        public DateOnly? EndDate { get; init; }

        /// <summary>Fiş numarasında geçen metin.</summary>
        public string? ProcessNumber { get; init; }

        public bool? IsCompleted { get; init; }

        /// <summary><c>true</c>: satırı olanlar, <c>false</c>: satırsızlar, boş: hepsi.</summary>
        public bool? HasProduct { get; init; }
    }

    /// <summary>Listedeki fiş. <c>TotalQuantity</c> satırların adet toplamıdır.</summary>
    public sealed record WmsShelfProcessRow(
        Guid Id,
        string ProcessCode,
        string ProcessNumber,
        string WarehouseCode,
        string? WarehouseDescription,
        string? ToWarehouseCode,
        string? ToWarehouseDescription,
        string? Description,
        string? InternalDescription,
        bool PostsWarehouseStock,
        bool IsCompleted,
        int LineCount,
        int TotalQuantity,
        string? UserName,
        DateTime CreatedDate,
        DateTime? CompletedDate);

    /// <summary>Liste en çok <c>Rows</c>'taki kadar fiş döner; <c>TotalCount</c> süzgece uyan bütün fişlerin sayısıdır.</summary>
    public sealed record WmsShelfProcessListResponse(IReadOnlyList<WmsShelfProcessRow> Rows, int TotalCount);

    public sealed record WmsShelfProcessGetRequest(Guid CompanyId, Guid Id);

    /// <summary>
    /// Fişin başlığı: <c>Id</c> boşsa yeni fiş açılır. Satırı olan fişte depo, hedef depo ve "Depo stoğuna işle" değişmez
    /// (satırlar stoğa yazılmıştır); açıklamalar değişir.
    /// </summary>
    public sealed record WmsShelfProcessSaveRequest(Guid CompanyId, string ProcessCode, string WarehouseCode)
    {
        public Guid? Id { get; init; }

        public string? ToWarehouseCode { get; init; }

        public string? Description { get; init; }

        public string? InternalDescription { get; init; }

        public bool PostsWarehouseStock { get; init; }
    }

    /// <summary>Okutulan satır. <c>Shelf</c> raf kodu ya da barkodudur; rafsız depodan transferde boş kalır.</summary>
    public sealed record WmsShelfProcessAddLineRequest(Guid CompanyId, Guid ProcessId, string Barcode, int Quantity = 1)
    {
        public string? Shelf { get; init; }

        /// <summary>Raflar arası transferde hedef raf.</summary>
        public string? ToShelf { get; init; }
    }

    /// <summary>Rafın bütün ürünleri satır olur (Raf Sıfırla; Raflar Arası Transfer'de "Rafı Taşı", <c>ToShelf</c> ile).</summary>
    public sealed record WmsShelfProcessAddShelfRequest(Guid CompanyId, Guid ProcessId, string Shelf)
    {
        public string? ToShelf { get; init; }
    }

    public sealed record WmsShelfProcessLineRequest(Guid CompanyId, Guid ProcessId, Guid LineId);

    public sealed record WmsShelfProcessCompleteRequest(Guid CompanyId, Guid ProcessId);

    /// <summary>Fişin satırı: ürün, raf (transferde hedef raf) ve adet.</summary>
    public sealed record WmsShelfProcessLineView(
        Guid Id,
        string? ShelfCode,
        string? ToShelfCode,
        WmsOperationItem Item,
        string? Barcode,
        int Quantity,
        DateTime UpdatedDate);

    /// <summary>Fiş ve satırları (son okutulan üstte). <c>Message</c> son işlemin sonucudur (ör. "Raf sıfırlandı: 12 ürün").</summary>
    public sealed record WmsShelfProcessDetail(
        WmsShelfProcessRow Process,
        IReadOnlyList<WmsShelfProcessLineView> Lines,
        string? CompletedUserName)
    {
        public string? Message { get; init; }
    }
}
