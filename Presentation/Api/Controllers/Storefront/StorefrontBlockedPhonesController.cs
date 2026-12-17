using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: sohbete yazamayan cep telefonları. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontBlockedPhonesController(IStorefrontBlockedPhoneService blockedPhoneService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Şirketin engelli numaraları, son eklenen başta.</summary>
    [AiAction("storefront.list_blocked_phones", AiAppActionKind.Read, "Asistanın engel listesindeki telefon numaraları.", MenuUrl = MenuUrls.StorefrontSettings)]
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<StorefrontBlockedPhoneResponse>>>> GetAsync(CancellationToken cancellationToken)
    {
        var data = await blockedPhoneService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<StorefrontBlockedPhoneResponse>>.Success(data));
    }

    /// <summary>Numarayı engeller; numaranın açık sohbetleri de kapanır.</summary>
    [AiAction("storefront.block_phone", AiAppActionKind.Change, "Telefon numarasını asistanın engel listesine ekler.", MenuUrl = MenuUrls.StorefrontSettings, CurrentValueAction = "storefront.list_blocked_phones")]
    [HttpPost("add")]
    public async Task<ActionResult<ApiResponse<StorefrontBlockedPhoneResponse>>> AddAsync(
        [FromBody] AddStorefrontBlockedPhoneRequest request,
        CancellationToken cancellationToken)
    {
        var data = await blockedPhoneService.AddAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontBlockedPhoneResponse>.Success(data));
    }

    /// <summary>Numaranın engelini kaldırır; sohbetlerine yeniden yazabilir.</summary>
    [AiAction("storefront.unblock_phone", AiAppActionKind.Change, "Telefon numarasını asistanın engel listesinden çıkarır.", MenuUrl = MenuUrls.StorefrontSettings, CurrentValueAction = "storefront.list_blocked_phones")]
    [HttpPost("remove")]
    public async Task<ActionResult<ApiResponse<bool>>> RemoveAsync(
        [FromBody] RemoveStorefrontBlockedPhoneRequest request,
        CancellationToken cancellationToken)
    {
        await blockedPhoneService.RemoveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
