using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Knowledge;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: site chatbotunun cevap verirken kullandığı mağaza bilgileri (kargo, iade, ödeme, beden tablosu…).
/// Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; başka şirketin kaydı bulunamadı döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontKnowledgeController(IStorefrontKnowledgeService knowledgeService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Şirketin mağaza bilgileri (sıra numarasına göre).</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontKnowledgeResponse>>>> GetAllAsync(CancellationToken cancellationToken)
    {
        var data = await knowledgeService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontKnowledgeResponse>>.Success(data));
    }

    /// <summary>Mağaza bilgisini ekler (Id boşsa) ya da günceller.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<StorefrontKnowledgeResponse>>> SaveAsync(
        [FromBody] SaveStorefrontKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        var data = await knowledgeService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontKnowledgeResponse>.Success(data));
    }

    /// <summary>Mağaza bilgisini siler.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync(
        [FromBody] DeleteStorefrontKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        await knowledgeService.DeleteAsync(CurrentUserId, request.Id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
