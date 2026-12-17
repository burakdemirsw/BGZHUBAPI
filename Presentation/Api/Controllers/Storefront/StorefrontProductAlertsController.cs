using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.ProductAlert;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nda bırakılan "gelince haber ver" ve "fiyatı düşünce haber ver" istekleri (Haber Bekleyenler
/// ekranı, salt okunur). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontProductAlertsController(IStorefrontProductAlertPanelService alertService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>İstekler (yeniden eskiye) ve durum sayıları: bekliyor, SMS gitti, gönderilemedi, süresi doldu.</summary>
    [AiAction("storefront.list_product_alerts", AiAppActionKind.Read, "Ürün stoğa girince haber verilmesini isteyen müşteriler.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontProductAlertListResponse>>> GetListAsync(
        [FromBody] StorefrontProductAlertListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductAlertListResponse>.Success(data));
    }

    /// <summary>Haber beklenen ürünler ve her birini bekleyen kişi sayısı, en çok beklenen önce.</summary>
    [AiAction("storefront.list_awaited_products", AiAppActionKind.Read, "Haber beklenen ürünler ve her birini bekleyen kişi sayısı.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("products")]
    public async Task<ActionResult<ApiResponse<StorefrontProductAlertProductListResponse>>> GetProductsAsync(
        [FromBody] StorefrontProductAlertProductListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await alertService.GetProductsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductAlertProductListResponse>.Success(data));
    }
}
