using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: asistanın tanıdığı ürünler (Ürünler ekranı, salt okunur). Şirket ve e-ticaret sitesi istekte gelmez,
/// oturumdaki kullanıcının asistan kaydından okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontProductsController(IStorefrontProductPanelService productService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ürün listesi, stok özeti, süzgeç seçenekleri ve ürün taramasının durumu.</summary>
    [AiAction("storefront.list_products", AiAppActionKind.Read, "Asistanın bildiği ürünler (siteden alınan ürün dizini).", MenuUrl = MenuUrls.StorefrontProducts)]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontProductListResponse>>> GetListAsync(
        [FromBody] StorefrontProductListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await productService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontProductListResponse>.Success(data));
    }
}
