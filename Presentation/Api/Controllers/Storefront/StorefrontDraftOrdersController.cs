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
/// Panel: Web Sitesi AI Asistanı'nda sepete ürün eklenip sipariş verilmeyen sohbetler (Taslak Siparişler ekranı, salt
/// okunur). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; başka şirketin taslağı bulunamadı sayılır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontDraftOrdersController(IStorefrontDraftOrderPanelService draftOrderService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Taslak listesi (son değişen önce) ve adım sayıları: sepette, bilgilerini girdi, onayda bıraktı.</summary>
    [AiAction("storefront.list_draft_orders", AiAppActionKind.Read, "Sohbette hazırlanıp tamamlanmamış sipariş taslakları.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontDraftOrderListResponse>>> GetListAsync(
        [FromBody] StorefrontDraftOrderListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await draftOrderService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontDraftOrderListResponse>.Success(data));
    }

    /// <summary>Taslak ayrıntısı: sepetteki ürünler, girildiyse müşteri, adres ve ödeme yöntemi.</summary>
    [AiAction("storefront.get_draft_order", AiAppActionKind.Read, "Tek sipariş taslağının ayrıntısı.", MenuUrl = MenuUrls.StorefrontOrders)]
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<StorefrontDraftOrderDetailResponse>>> GetDetailAsync(
        [FromBody] StorefrontOrderIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await draftOrderService.GetDetailAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontDraftOrderDetailResponse>.Success(data));
    }
}
