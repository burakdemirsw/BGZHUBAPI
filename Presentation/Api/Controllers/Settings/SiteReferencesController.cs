using Api.Common;
using Api.Common.Models;
using Application.DTOs.SiteReference;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Herkese açık sayfalardaki referans firmaların ve iş ortaklarının yönetimi (dbo.SiteReferences, <c>Kind</c>); yalnız
/// Sistem Yöneticisi. Ana sayfanın okuduğu giriş istemeyen uç HomeContentController'dadır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class SiteReferencesController : ControllerBase
{
    private readonly ISiteReferenceService _siteReferenceService;

    public SiteReferencesController(ISiteReferenceService siteReferenceService)
    {
        _siteReferenceService = siteReferenceService;
    }

    /// <summary>Bütün referanslar ve iş ortakları, türe ve sıraya göre (pasifler dahil).</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<SiteReferenceResponse>>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await _siteReferenceService.GetListAsync(cancellationToken);
        return Ok(ApiResponse<List<SiteReferenceResponse>>.Success(data, data.Count));
    }

    /// <summary>Referans / iş ortağı ekler (Id boş) ya da düzeltir; OrderIndex verilirse türü içinde o sıraya yerleştirir.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<SiteReferenceResponse>>> SaveAsync([FromBody] SaveSiteReferenceRequest request, CancellationToken cancellationToken)
    {
        var data = await _siteReferenceService.SaveAsync(request, cancellationToken);
        return Ok(ApiResponse<SiteReferenceResponse>.Success(data));
    }

    /// <summary>Referansı siler.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync([FromBody] DeleteSiteReferenceRequest request, CancellationToken cancellationToken)
    {
        await _siteReferenceService.DeleteAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Referans silindi."));
    }
}
