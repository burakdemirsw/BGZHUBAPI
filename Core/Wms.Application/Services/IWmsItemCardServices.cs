using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Wms.Application.DTOs.Item;

namespace Wms.Application.Services
{
    /// <summary>
    /// Ürün kartı: yeni ürün, kart alanları, açıklamalar, notlar, özellikler ve hiyerarşi (RAFTAKİP → Ürünler). Ürünün uçları
    /// <c>id</c> ile çağrılır; alt kaydın (not, açıklama) bu ürüne ait olduğu denetlenir.
    /// </summary>
    public interface IWmsItemCardService
    {
        /// <summary>Yeni ürün açar (kart + Türkçe açıklama). Varyantsız ürünün tek varyantı da açılır.</summary>
        Task<WmsItemCreatedResponse> CreateAsync(WmsItemCardSaveRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Benzer ürün seçiminde ürün arar (kod, ad, barkod).</summary>
        Task<List<WmsItemPickItem>> SearchAsync(WmsItemSearchRequest request, CancellationToken cancellationToken = default);

        /// <summary>Kart alanlarını ve Türkçe adı günceller; ürün kodu değişmez.</summary>
        Task UpdateCardAsync(Guid id, WmsItemCardSaveRequest request, Guid userId, CancellationToken cancellationToken = default);

        Task SaveDescriptionAsync(Guid id, WmsItemDescriptionSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task DeleteDescriptionAsync(Guid id, WmsItemDescriptionDeleteRequest request, CancellationToken cancellationToken = default);

        Task AddNoteAsync(Guid id, WmsItemNoteSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task UpdateNoteAsync(Guid id, Guid noteId, WmsItemNoteSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task DeleteNoteAsync(Guid id, Guid noteId, CancellationToken cancellationToken = default);

        Task SaveAttributeAsync(Guid id, WmsItemAttributeSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task DeleteAttributeAsync(Guid id, WmsItemAttributeDeleteRequest request, CancellationToken cancellationToken = default);

        /// <summary>Ürünün hiyerarşi dalını seçer; dal ya da değer yoksa açılır. Boş liste hiyerarşiyi kaldırır.</summary>
        Task SaveHierarchyAsync(Guid id, WmsItemHierarchySaveRequest request, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>Ürünün varyantları, varyant bazında barkodları ve fiyatları.</summary>
    public interface IWmsItemVariantService
    {
        Task AddVariantAsync(Guid id, WmsItemVariantCreateRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task UpdateVariantAsync(Guid id, Guid variantId, WmsItemVariantUpdateRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Barkodu, stok hareketi ya da belge satırı olan varyant silinmez.</summary>
        Task DeleteVariantAsync(Guid id, Guid variantId, CancellationToken cancellationToken = default);

        Task AddBarcodeAsync(Guid id, WmsItemBarcodeCreateRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task SetDefaultBarcodeAsync(Guid id, Guid barcodeId, Guid userId, CancellationToken cancellationToken = default);
        Task DeleteBarcodeAsync(Guid id, Guid barcodeId, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Fiyat girer (ürün geneli ya da seçili varyantlar); aynı tip + varyant + tarih varsa günceller.</summary>
        Task SavePriceAsync(Guid id, WmsItemPriceSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task DeletePriceAsync(Guid id, Guid priceId, CancellationToken cancellationToken = default);
    }

    /// <summary>Ürün fotoğrafları (genel, renk ya da beden bazında). Siteden gelen fotoğrafı ürün aktarımı yeniler.</summary>
    public interface IWmsItemGalleryService
    {
        Task AddImageAsync(Guid id, WmsItemImageCreateRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task SetDefaultImageAsync(Guid id, Guid imageId, Guid userId, CancellationToken cancellationToken = default);
        Task DeleteImageAsync(Guid id, Guid imageId, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>Benzer ürünler (ürün kodu bazında ara tablo) ve benzerlik tipleri.</summary>
    public interface IWmsItemSimilarityService
    {
        Task AddSimilarAsync(Guid id, WmsItemSimilarityCreateRequest request, Guid userId, CancellationToken cancellationToken = default);

        /// <summary>Bağı siler; öbür üründe aynı tiple karşılığı varsa o da silinir.</summary>
        Task DeleteSimilarAsync(Guid id, Guid similarityId, CancellationToken cancellationToken = default);

        Task<WmsSimilarityTypeOption> SaveTypeAsync(WmsSimilarityTypeSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Ürünün yıkama talimatı (tekstil bakım sembolleri, Nebim prItemTextileCareSymbol): ürün + renk + ülke + grup başına tek sembol.
    /// Gruplar ve semboller Nebim'den gelen ortak tanımdır.
    /// </summary>
    public interface IWmsItemTextileCareService
    {
        /// <summary>Gruplar ve sembolleri, resmiyle; pasifler dahil.</summary>
        Task<List<WmsTextileCareGroupOption>> GetSymbolsAsync(CancellationToken cancellationToken = default);

        /// <summary>Ürünün bir renk + ülke talimatını verilen sembollerle değiştirir; boş liste o talimatı siler.</summary>
        Task SaveAsync(Guid id, WmsItemTextileCareSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Ürün formlarının seçim listeleri ve şirketin ürün tanımları: fiyat tipleri, hiyerarşi seviyeleri ve değerleri. Şirketin hiç fiyat
    /// tipi / benzerlik tipi yoksa ilk okumada varsayılanları yazılır.
    /// </summary>
    public interface IWmsItemDefinitionService
    {
        Task<WmsItemFormOptions> GetFormOptionsAsync(Guid companyId, Guid userId, CancellationToken cancellationToken = default);
        Task<WmsPriceTypeOption> SavePriceTypeAsync(WmsPriceTypeSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task SaveHierarchyLevelNameAsync(WmsHierarchyLevelNameSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
        Task<WmsHierarchyValueOption> SaveHierarchyValueAsync(WmsHierarchyValueSaveRequest request, Guid userId, CancellationToken cancellationToken = default);
    }
}
