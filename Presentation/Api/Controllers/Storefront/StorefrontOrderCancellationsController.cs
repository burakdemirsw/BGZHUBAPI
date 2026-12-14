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
/// Panel: müşterilerin sohbetten iptal ettiği siparişler (Siparişler → İptaller, salt okunur). Şirket istekte gelmez, oturumdaki
/// kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontOrderCancellationsController(IStorefrontOrderCancellationPanelService cancellationService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>İptaller ve iptal talepleri (en yeni önce), durum sayıları ve süzülenlerin toplam tutarı.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontOrderCancellationListResponse>>> GetListAsync(
        [FromBody] StorefrontOrderCancellationListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await cancellationService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontOrderCancellationListResponse>.Success(data));
    }
}
