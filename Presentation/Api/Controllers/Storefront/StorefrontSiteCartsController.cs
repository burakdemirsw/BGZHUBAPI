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
/// Panel: Web Sitesi AI Asistanı → Siparişler → Sitedeki Sepetler (salt okunur). Sepetler şirketin bağlı e-ticaret sitesinden
/// anlık okunur; sohbeti kullanmayan ziyaretçilerinkiler de gelir. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontSiteCartsController(IStorefrontSiteCartPanelService siteCartService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Seçilen günlerdeki dolu sepetler (en yeni önce), ürünleriyle; üye / ziyaretçi sayıları.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontSiteCartListResponse>>> GetListAsync(
        [FromBody] StorefrontSiteCartListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await siteCartService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontSiteCartListResponse>.Success(data));
    }
}
