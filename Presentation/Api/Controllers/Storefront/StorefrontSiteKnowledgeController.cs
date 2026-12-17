using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.SiteKnowledge;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nın Bilgi Bankası'nı mağazanın sitesinden doldurma ("AI ile Yap"). Kayıtlar
/// api/KnowledgeBase ile yönetilir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontSiteKnowledgeController(IStorefrontSiteKnowledgeService siteKnowledgeService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sitenin bilgi sayfalarından kaydedilmemiş Bilgi Bankası kayıtları; bir dakika kadar sürebilir.</summary>
    [HttpPost("suggest")]
    public async Task<ActionResult<ApiResponse<SuggestStorefrontSiteKnowledgeResponse>>> SuggestAsync(
        [FromBody] SuggestStorefrontSiteKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        var data = await siteKnowledgeService.SuggestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SuggestStorefrontSiteKnowledgeResponse>.Success(data));
    }
}
