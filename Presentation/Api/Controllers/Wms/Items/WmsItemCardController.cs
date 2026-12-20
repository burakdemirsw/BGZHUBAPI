using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;
using Wms.Domain.Entities;

namespace Api.Controllers.Wms.Items;

/// <summary>
/// Ürün Detayı'nın sekmeleri: kart, açıklamalar, varyantlar, barkodlar, notlar, fotoğraflar, fiyatlar, özellikler, hiyerarşi, benzer
/// ürünler ve yıkama talimatı. Ürünün şirketi <c>id</c>'den denetlenir; alt kayıt (varyant, barkod ...) yalnız bu ürünün satırlarında aranır. Ekran her
/// değişiklikten sonra <c>GET {id}/details</c>'i yeniden okur.
/// </summary>
[WmsRecordAccessRequired(typeof(WmsItem))]
[MenuAccessRequired(MenuUrls.WmsItems)]
[Route("api/wms/items")]
public class WmsItemCardController(
    IWmsItemCardService cards,
    IWmsItemVariantService variants,
    IWmsItemGalleryService gallery,
    IWmsItemSimilarityService similarities,
    IWmsItemTextileCareService textileCare) : WmsControllerBase
{
    // ── Kart ve açıklamalar ──

    /// <summary>Kart alanları ve Türkçe ad; ürün kodu değişmez.</summary>
    [HttpPost("{id:guid}/card")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateCardAsync(Guid id, [FromBody] WmsItemCardSaveRequest request, CancellationToken cancellationToken)
    {
        await cards.UpdateCardAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Ürün kartı kaydedildi.");
    }

    [HttpPost("{id:guid}/descriptions")]
    public async Task<ActionResult<ApiResponse<object>>> SaveDescriptionAsync(Guid id, [FromBody] WmsItemDescriptionSaveRequest request, CancellationToken cancellationToken)
    {
        await cards.SaveDescriptionAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Açıklama kaydedildi.");
    }

    [HttpPost("{id:guid}/descriptions/delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDescriptionAsync(Guid id, [FromBody] WmsItemDescriptionDeleteRequest request, CancellationToken cancellationToken)
    {
        await cards.DeleteDescriptionAsync(id, request, cancellationToken);
        return Done("Açıklama silindi.");
    }

    // ── Varyantlar ──

    [HttpPost("{id:guid}/variants")]
    public async Task<ActionResult<ApiResponse<object>>> AddVariantAsync(Guid id, [FromBody] WmsItemVariantCreateRequest request, CancellationToken cancellationToken)
    {
        await variants.AddVariantAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Varyant eklendi.");
    }

    [HttpPost("{id:guid}/variants/{variantId:guid}/update")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateVariantAsync(Guid id, Guid variantId, [FromBody] WmsItemVariantUpdateRequest request, CancellationToken cancellationToken)
    {
        await variants.UpdateVariantAsync(id, variantId, request, RequiredUserId, cancellationToken);
        return Done("Varyant kaydedildi.");
    }

    /// <summary>Barkodu, stoğu ya da belge satırı olan varyant silinmez (pasif yapılır).</summary>
    [HttpPost("{id:guid}/variants/delete/{variantId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteVariantAsync(Guid id, Guid variantId, CancellationToken cancellationToken)
    {
        await variants.DeleteVariantAsync(id, variantId, cancellationToken);
        return Done("Varyant silindi.");
    }

    // ── Barkodlar ──

    [HttpPost("{id:guid}/barcodes")]
    public async Task<ActionResult<ApiResponse<object>>> AddBarcodeAsync(Guid id, [FromBody] WmsItemBarcodeCreateRequest request, CancellationToken cancellationToken)
    {
        await variants.AddBarcodeAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Barkod eklendi.");
    }

    [HttpPost("{id:guid}/barcodes/{barcodeId:guid}/default")]
    public async Task<ActionResult<ApiResponse<object>>> SetDefaultBarcodeAsync(Guid id, Guid barcodeId, CancellationToken cancellationToken)
    {
        await variants.SetDefaultBarcodeAsync(id, barcodeId, RequiredUserId, cancellationToken);
        return Done("Varsayılan barkod değişti.");
    }

    [HttpPost("{id:guid}/barcodes/delete/{barcodeId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteBarcodeAsync(Guid id, Guid barcodeId, CancellationToken cancellationToken)
    {
        await variants.DeleteBarcodeAsync(id, barcodeId, RequiredUserId, cancellationToken);
        return Done("Barkod silindi.");
    }

    // ── Notlar ──

    [HttpPost("{id:guid}/notes")]
    public async Task<ActionResult<ApiResponse<object>>> AddNoteAsync(Guid id, [FromBody] WmsItemNoteSaveRequest request, CancellationToken cancellationToken)
    {
        await cards.AddNoteAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Not eklendi.");
    }

    [HttpPost("{id:guid}/notes/{noteId:guid}/update")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateNoteAsync(Guid id, Guid noteId, [FromBody] WmsItemNoteSaveRequest request, CancellationToken cancellationToken)
    {
        await cards.UpdateNoteAsync(id, noteId, request, RequiredUserId, cancellationToken);
        return Done("Not kaydedildi.");
    }

    [HttpPost("{id:guid}/notes/delete/{noteId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteNoteAsync(Guid id, Guid noteId, CancellationToken cancellationToken)
    {
        await cards.DeleteNoteAsync(id, noteId, cancellationToken);
        return Done("Not silindi.");
    }

    // ── Fotoğraflar ──

    /// <summary>Fotoğrafı ekler (yüklenen dosyanın ya da bir web sayfasındaki fotoğrafın adresi). Elle eklenen fotoğrafa aktarım dokunmaz.</summary>
    [HttpPost("{id:guid}/images")]
    public async Task<ActionResult<ApiResponse<object>>> AddImageAsync(Guid id, [FromBody] WmsItemImageCreateRequest request, CancellationToken cancellationToken)
    {
        await gallery.AddImageAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Fotoğraf eklendi.");
    }

    [HttpPost("{id:guid}/images/{imageId:guid}/default")]
    public async Task<ActionResult<ApiResponse<object>>> SetDefaultImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken)
    {
        await gallery.SetDefaultImageAsync(id, imageId, RequiredUserId, cancellationToken);
        return Done("Kapak fotoğrafı değişti.");
    }

    [HttpPost("{id:guid}/images/delete/{imageId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteImageAsync(Guid id, Guid imageId, CancellationToken cancellationToken)
    {
        await gallery.DeleteImageAsync(id, imageId, RequiredUserId, cancellationToken);
        return Done("Fotoğraf silindi.");
    }

    // ── Fiyatlar ──

    /// <summary>Fiyat girer: varyant seçilmezse ürünün genel fiyatı, seçilirse her varyantın kendi fiyatı.</summary>
    [HttpPost("{id:guid}/prices")]
    public async Task<ActionResult<ApiResponse<object>>> SavePriceAsync(Guid id, [FromBody] WmsItemPriceSaveRequest request, CancellationToken cancellationToken)
    {
        await variants.SavePriceAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Fiyat kaydedildi.");
    }

    [HttpPost("{id:guid}/prices/delete/{priceId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeletePriceAsync(Guid id, Guid priceId, CancellationToken cancellationToken)
    {
        await variants.DeletePriceAsync(id, priceId, cancellationToken);
        return Done("Fiyat silindi.");
    }

    // ── Özellikler ve hiyerarşi ──

    [HttpPost("{id:guid}/attributes")]
    public async Task<ActionResult<ApiResponse<object>>> SaveAttributeAsync(Guid id, [FromBody] WmsItemAttributeSaveRequest request, CancellationToken cancellationToken)
    {
        await cards.SaveAttributeAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Özellik kaydedildi.");
    }

    [HttpPost("{id:guid}/attributes/delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAttributeAsync(Guid id, [FromBody] WmsItemAttributeDeleteRequest request, CancellationToken cancellationToken)
    {
        await cards.DeleteAttributeAsync(id, request, cancellationToken);
        return Done("Özellik kaldırıldı.");
    }

    /// <summary>Ürünün hiyerarşi dalı; boş liste hiyerarşiyi kaldırır.</summary>
    [HttpPost("{id:guid}/hierarchy")]
    public async Task<ActionResult<ApiResponse<object>>> SaveHierarchyAsync(Guid id, [FromBody] WmsItemHierarchySaveRequest request, CancellationToken cancellationToken)
    {
        await cards.SaveHierarchyAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Hiyerarşi kaydedildi.");
    }

    // ── Benzer ürünler ──

    [HttpPost("{id:guid}/similar")]
    public async Task<ActionResult<ApiResponse<object>>> AddSimilarAsync(Guid id, [FromBody] WmsItemSimilarityCreateRequest request, CancellationToken cancellationToken)
    {
        await similarities.AddSimilarAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Benzer ürün eklendi.");
    }

    [HttpPost("{id:guid}/similar/delete/{similarityId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteSimilarAsync(Guid id, Guid similarityId, CancellationToken cancellationToken)
    {
        await similarities.DeleteSimilarAsync(id, similarityId, cancellationToken);
        return Done("Benzer ürün kaldırıldı.");
    }

    // ── Yıkama talimatı ──

    /// <summary>Ürünün bir renk + ülke talimatını gönderilen sembollerle değiştirir (grup başına tek sembol); boş liste talimatı siler.</summary>
    [HttpPost("{id:guid}/textile-care")]
    public async Task<ActionResult<ApiResponse<object>>> SaveTextileCareAsync(Guid id, [FromBody] WmsItemTextileCareSaveRequest request, CancellationToken cancellationToken)
    {
        await textileCare.SaveAsync(id, request, RequiredUserId, cancellationToken);
        return Done("Yıkama talimatı kaydedildi.");
    }

    private ActionResult<ApiResponse<object>> Done(string message) => Ok(ApiResponse<object>.NoContent(message));
}
