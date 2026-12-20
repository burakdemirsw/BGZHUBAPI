using System;
using System.Collections.Generic;

namespace Wms.Application.DTOs.Item
{
    // ══════════════════════════════════════════════════════════════
    // Ürün kartı ekranının seçim listeleri (POST api/wms/item-definitions/form-options)
    // ══════════════════════════════════════════════════════════════

    public record WmsItemFormOptionsRequest(Guid CompanyId);

    /// <summary>Ürün listesi ve detayındaki formların bütün seçim listeleri; tek istekte gelir.</summary>
    public record WmsItemFormOptions(
        List<WmsCodeOption> ItemTypes,
        List<WmsCodeOption> ItemDimTypes,
        List<WmsCodeOption> UnitsOfMeasure,
        List<WmsCodeOption> TaxGroups,
        List<WmsLanguageOption> Languages,
        List<WmsCodeOption> BarcodeTypes,
        List<WmsCodeOption> Colors,
        List<WmsCodeOption> Sizes,
        List<WmsPriceTypeOption> PriceTypes,
        List<WmsCodeOption> Currencies,
        List<WmsAttributeTypeOption> AttributeTypes,
        List<WmsHierarchyLevelOption> HierarchyLevels,
        List<WmsSimilarityTypeOption> SimilarityTypes);

    /// <summary>Kod + ekranda görünen ad. Kod sayıysa da metin olarak döner (ör. ürün tipi "1").</summary>
    public record WmsCodeOption(string Code, string? Description, bool IsActive = true);

    public record WmsLanguageOption(string Code, string Description, bool IsRequired);

    public record WmsPriceTypeOption(string Code, string? Description, string CurrencyCode, bool IsVatIncluded, bool IsActive);

    public record WmsAttributeTypeOption(string Code, string? Description, bool IsRequired, List<WmsCodeOption> Values);

    /// <summary>Hiyerarşi seviyesi (1 Ana Kategori, 2 Alt Kategori ...) ve o seviyede kullanılan değerler.</summary>
    public record WmsHierarchyLevelOption(int LevelNumber, string LevelName, bool IsNamed, List<WmsHierarchyValueOption> Values);

    public record WmsHierarchyValueOption(int Code, string? Description, bool IsActive);

    public record WmsSimilarityTypeOption(string Code, string Description, int SortOrder, bool IsActive);

    // ══════════════════════════════════════════════════════════════
    // Ürün kartı (Items)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Yeni ürün (POST api/wms/item-definitions/items/create) ve kart güncelleme (POST api/wms/items/{id}/card).
    /// Güncellemede ItemCode değişmez (bütün tablolar ona bağlı), gönderilse de yok sayılır.
    /// ItemDescription ürünün Türkçe adıdır (ItemDescriptions, TR).
    /// </summary>
    public record WmsItemCardSaveRequest(
        Guid CompanyId,
        string ItemCode,
        byte ItemTypeCode,
        byte? ItemDimTypeCode,
        string ItemDescription,
        string? UnitOfMeasureCode1,
        string? ItemTaxGrCode,
        bool UsePOS,
        bool UseStore,
        bool UseInternet,
        bool UseSerialNumber,
        bool UseBatch,
        bool IsActive);

    public record WmsItemCreatedResponse(Guid Id, string ItemCode);

    // ══════════════════════════════════════════════════════════════
    // Açıklamalar (ItemDescriptions)
    // ══════════════════════════════════════════════════════════════

    public record WmsItemDescriptionSaveRequest(string LangCode, string ItemDescription, string? LongDescription);

    /// <summary>Türkçe açıklama silinmez.</summary>
    public record WmsItemDescriptionDeleteRequest(string LangCode);

    // ══════════════════════════════════════════════════════════════
    // Varyantlar (ItemVariants)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Varyant ekler. Kod boş, ad doluysa koddan üretilir ("Açık Mavi" → ACIKMAVI); kod tanımlı değilse renk / beden açılır.
    /// Varyant tipi kuralı: Varyantsız → renk ve beden boş (tek varyant), Renk → renk zorunlu, beden boş,
    /// Renk ve Beden → ikisi de zorunlu.
    /// </summary>
    public record WmsItemVariantCreateRequest(
        string? ColorCode,
        string? ColorDescription,
        string? ItemDim1Code,
        string? ItemDim1Description);

    public record WmsItemVariantUpdateRequest(bool IsActive, bool UseInternet, bool IsSalesOrderClosed, bool IsPurchaseOrderClosed);

    // ══════════════════════════════════════════════════════════════
    // Barkodlar (ItemBarcodes) — varyant bazında
    // ══════════════════════════════════════════════════════════════

    public record WmsItemBarcodeCreateRequest(Guid VariantId, string Barcode, string BarcodeTypeCode, int Quantity = 1);

    // ══════════════════════════════════════════════════════════════
    // Notlar (ItemNotes)
    // ══════════════════════════════════════════════════════════════

    public record WmsItemNoteSaveRequest(string Note);

    // ══════════════════════════════════════════════════════════════
    // Görseller (ItemImages)
    // ══════════════════════════════════════════════════════════════

    /// <summary>Renk / beden boşsa ürünün genel görselidir. Adres yüklenen dosyanın adresi ya da bir web adresidir.</summary>
    public record WmsItemImageCreateRequest(string ImageUrl, string? ColorCode, string? ItemDim1Code);

    // ══════════════════════════════════════════════════════════════
    // Fiyatlar (ItemBasePrices)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Fiyat girer. VariantIds boşsa ürünün genel fiyatıdır (bütün varyantlar); doluysa her varyanta ayrı satır yazılır.
    /// Aynı tip + varyant + tarih için kayıt varsa güncellenir. Para birimi boşsa fiyat tipinin para birimi, tarih boşsa bugün.
    /// </summary>
    public record WmsItemPriceSaveRequest(
        string BasePriceCode,
        decimal Price,
        string? CurrencyCode,
        DateOnly? PriceDate,
        List<Guid>? VariantIds);

    // ══════════════════════════════════════════════════════════════
    // Özellikler (ItemAttributes)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürüne özellik atar (tip başına tek değer; varsa değiştirilir). Tip / değer kodu boş, adı doluysa yeni tip / değer açılır.
    /// </summary>
    public record WmsItemAttributeSaveRequest(
        string? AttributeTypeCode,
        string? AttributeTypeDescription,
        string? AttributeCode,
        string? AttributeDescription);

    public record WmsItemAttributeDeleteRequest(string AttributeTypeCode);

    // ══════════════════════════════════════════════════════════════
    // Hiyerarşi (ProductHierarchy)
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürünün hiyerarşi dalını seçer: Levels 1. seviyeden başlar, sıra boşluksuzdur. Her seviyede ya var olan değerin kodu
    /// ya da yeni değerin adı verilir. Dal (seviyelerin birleşimi) yoksa açılır. Liste boşsa ürünün hiyerarşisi kaldırılır.
    /// </summary>
    public record WmsItemHierarchySaveRequest(List<WmsHierarchyPick> Levels);

    public record WmsHierarchyPick(int? Code, string? NewDescription);

    // ══════════════════════════════════════════════════════════════
    // Benzer ürünler (ItemSimilarities) — ürün kodu bazında
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Benzer ürün ekler. IsMutual doluysa öbür ürüne de aynı tiple bu ürün eklenir (silerken de ikisi birlikte silinir).
    /// </summary>
    public record WmsItemSimilarityCreateRequest(string SimilarItemCode, string SimilarityTypeCode, bool IsMutual = true);

    /// <summary>Benzer ürün aramasında dönen ürün (kod, ad, kapak görseli).</summary>
    public record WmsItemPickItem(Guid Id, string ItemCode, string? ItemDescription, string? ImageUrl);

    public record WmsItemSearchRequest(Guid CompanyId, string SearchTerm, int Take = 20);

    // ══════════════════════════════════════════════════════════════
    // Yıkama talimatı (ItemTextileCareSymbols) — Nebim prItemTextileCareSymbol
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Ürünün bir talimatını yazar: verilen renk + ülkenin sembolleri Symbols ile değiştirilir (grup başına tek sembol). Renk boşsa
    /// bütün renklerin talimatıdır, ülke boşsa TR. Boş liste o talimatı siler.
    /// </summary>
    public record WmsItemTextileCareSaveRequest(string? ColorCode, string? CountryCode, List<WmsTextileCarePick>? Symbols);

    public record WmsTextileCarePick(byte TextileCareSymbolGrCode, short TextileCareSymbolCode);

    /// <summary>Sembol grubu (Yıkama, Çamaşır Suyu, Kurutma, Sıkma, Ütü, Kuru Temizleme) ve sembolleri; Nebim'den gelen ortak tanım.</summary>
    public record WmsTextileCareGroupOption(byte Code, string? Description, bool IsActive, List<WmsTextileCareSymbolOption> Symbols);

    /// <summary>Etiketteki sembol. ImageDataUrl resmin kendisidir (data:image/jpeg;base64,...); resmi yoksa boş.</summary>
    public record WmsTextileCareSymbolOption(short Code, string? Description, string? ImageDataUrl, bool IsActive);

    // ══════════════════════════════════════════════════════════════
    // Tanım ekranları (api/wms/item-definitions/...)
    // ══════════════════════════════════════════════════════════════

    /// <summary>Fiyat tipi (BasePrice + BasePriceDesc TR). Kod kayıttan sonra değişmez.</summary>
    public record WmsPriceTypeSaveRequest(Guid CompanyId, string BasePriceCode, string Description, string CurrencyCode, bool IsVatIncluded, bool IsActive);

    /// <summary>Hiyerarşi seviyesinin adı (dfProductHierarchyLevelNames, TR).</summary>
    public record WmsHierarchyLevelNameSaveRequest(Guid CompanyId, int LevelNumber, string LevelName);

    /// <summary>Hiyerarşi değeri (cdProductHierarchyLevel + Desc TR). Code boşsa yeni değer açılır.</summary>
    public record WmsHierarchyValueSaveRequest(Guid CompanyId, int LevelNumber, int? Code, string Description, bool IsActive);

    /// <summary>Benzerlik tipi (Benzer, Alternatif, Kombin ...). Kod kayıttan sonra değişmez; boşsa addan üretilir.</summary>
    public record WmsSimilarityTypeSaveRequest(Guid CompanyId, string? SimilarityTypeCode, string Description, int SortOrder, bool IsActive);

    public record WmsDefinitionsRequest(Guid CompanyId);
}
