using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Item;
using Wms.Application.Services;

namespace Api.Controllers.Wms.Items;

/// <summary>
/// RAFTAKİP → Ürünler: ürün formlarının seçim listeleri, yeni ürün, ürün arama ve şirketin ürün tanımları (fiyat tipleri, hiyerarşi,
/// benzerlik tipleri). Gövdedeki <c>companyId</c> denetlenir; tanımı değiştiren uç kendi menüsünün yetkisini ister.
/// </summary>
[CompanyAccessRequired]
[Route("api/wms/item-definitions")]
public class WmsItemDefinitionsController(
    IWmsItemDefinitionService definitions,
    IWmsItemCardService cards,
    IWmsItemSimilarityService similarities,
    IWmsItemTextileCareService textileCare) : WmsControllerBase
{
    /// <summary>Bütün seçim listeleri (tip, birim, renk, beden, fiyat tipi, özellik, hiyerarşi, benzerlik tipi); pasifler dahil.</summary>
    [HttpPost("form-options")]
    public async Task<ActionResult<ApiResponse<WmsItemFormOptions>>> GetFormOptionsAsync([FromBody] WmsItemFormOptionsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<WmsItemFormOptions>.Success(await definitions.GetFormOptionsAsync(request.CompanyId, RequiredUserId, cancellationToken)));

    /// <summary>Yeni ürün; yanıttaki kimlikle ürün detayı açılır.</summary>
    [MenuAccessRequired(MenuUrls.WmsItems)]
    [HttpPost("items/create")]
    public async Task<ActionResult<ApiResponse<WmsItemCreatedResponse>>> CreateItemAsync([FromBody] WmsItemCardSaveRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<WmsItemCreatedResponse>.Success(await cards.CreateAsync(request, RequiredUserId, cancellationToken)));

    /// <summary>Benzer ürün seçimi için ürün arar (kod, ad, barkod).</summary>
    [MenuAccessRequired(MenuUrls.WmsItems)]
    [HttpPost("items/search")]
    public async Task<ActionResult<ApiResponse<List<WmsItemPickItem>>>> SearchItemsAsync([FromBody] WmsItemSearchRequest request, CancellationToken cancellationToken)
    {
        var data = await cards.SearchAsync(request, cancellationToken);
        return Ok(ApiResponse<List<WmsItemPickItem>>.Success(data, data.Count));
    }

    /// <summary>
    /// Yıkama talimatı sembolleri (Nebim'den gelen ortak tanım): gruplar ve sembolleri, resmiyle. Yanıt resimleri taşıdığından seçim
    /// listelerinden (form-options) ayrıdır; ekran Yıkama Talimatı bölümü açılınca bir kez okur.
    /// </summary>
    [MenuAccessRequired(MenuUrls.WmsItems)]
    [HttpPost("textile-care-symbols")]
    public async Task<ActionResult<ApiResponse<List<WmsTextileCareGroupOption>>>> GetTextileCareSymbolsAsync([FromBody] WmsDefinitionsRequest request, CancellationToken cancellationToken)
    {
        var data = await textileCare.GetSymbolsAsync(cancellationToken);
        return Ok(ApiResponse<List<WmsTextileCareGroupOption>>.Success(data, data.Count));
    }

    [MenuAccessRequired(MenuUrls.WmsPriceTypes)]
    [HttpPost("price-types/save")]
    public async Task<ActionResult<ApiResponse<WmsPriceTypeOption>>> SavePriceTypeAsync([FromBody] WmsPriceTypeSaveRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<WmsPriceTypeOption>.Success(await definitions.SavePriceTypeAsync(request, RequiredUserId, cancellationToken)));

    [MenuAccessRequired(MenuUrls.WmsProductHierarchy)]
    [HttpPost("hierarchy/level-name")]
    public async Task<ActionResult<ApiResponse<object>>> SaveHierarchyLevelNameAsync([FromBody] WmsHierarchyLevelNameSaveRequest request, CancellationToken cancellationToken)
    {
        await definitions.SaveHierarchyLevelNameAsync(request, RequiredUserId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Seviye adı kaydedildi."));
    }

    [MenuAccessRequired(MenuUrls.WmsProductHierarchy)]
    [HttpPost("hierarchy/value")]
    public async Task<ActionResult<ApiResponse<WmsHierarchyValueOption>>> SaveHierarchyValueAsync([FromBody] WmsHierarchyValueSaveRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<WmsHierarchyValueOption>.Success(await definitions.SaveHierarchyValueAsync(request, RequiredUserId, cancellationToken)));

    [MenuAccessRequired(MenuUrls.WmsItemSimilarityTypes)]
    [HttpPost("similarity-types/save")]
    public async Task<ActionResult<ApiResponse<WmsSimilarityTypeOption>>> SaveSimilarityTypeAsync([FromBody] WmsSimilarityTypeSaveRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<WmsSimilarityTypeOption>.Success(await similarities.SaveTypeAsync(request, RequiredUserId, cancellationToken)));
}
