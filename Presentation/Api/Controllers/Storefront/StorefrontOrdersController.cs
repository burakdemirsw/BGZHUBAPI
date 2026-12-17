using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nda onaylanan siparişler (Siparişler ekranı, salt okunur). Şirket istekte gelmez,
/// oturumdaki kullanıcıdan okunur; başka şirketin siparişi bulunamadı sayılır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontOrdersController(IStorefrontOrderPanelService orderService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sipariş listesi (en yeni önce) ve durum sayıları: iletilen, sonucu beklenen, oluşturulamayan.</summary>
    [AiAction("storefront.list_orders", AiAppActionKind.Read, "Asistanın sohbetten aldığı siparişler.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontOrderListResponse>>> GetListAsync(
        [FromBody] StorefrontOrderListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await orderService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontOrderListResponse>.Success(data));
    }

    /// <summary>Sipariş ayrıntısı: ürünler, müşteri, teslimat adresi, ödeme, not ve varsa hata.</summary>
    [AiAction("storefront.get_order", AiAppActionKind.Read, "Sohbetten alınan tek siparişin ayrıntısı.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<StorefrontOrderDetailResponse>>> GetDetailAsync(
        [FromBody] StorefrontOrderIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await orderService.GetDetailAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontOrderDetailResponse>.Success(data));
    }
}
