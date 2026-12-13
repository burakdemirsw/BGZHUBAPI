using System.Security.Claims;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Ortak bilgi bankası: AI uygulamalarının (AI Sohbet …) bilgi ve talimatları. Uygulama istek gövdesinde gelir; şirket istekten
/// alınmaz, token'daki kullanıcının şirketidir. Genel kayıtları ve talimatları yalnız Sistem Yöneticisi değiştirir
/// (yetki serviste).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class KnowledgeBaseController : ControllerBase
{
    private readonly IKnowledgeBaseService _knowledgeBaseService;

    public KnowledgeBaseController(IKnowledgeBaseService knowledgeBaseService)
    {
        _knowledgeBaseService = knowledgeBaseService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın seçilebilecek tipleri, koşulları, eklentileri ve kullanıcının Sistem Yöneticisi olup olmadığı.</summary>
    [HttpPost("meta")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseMetaResponse>>> GetMetaAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetMetaAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseMetaResponse>.Success(data));
    }

    /// <summary>Uygulamanın genel kayıtları ve kullanıcının şirketinin kayıtları.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<KnowledgeBaseEntryResponse>>>> GetEntriesAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetEntriesAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<KnowledgeBaseEntryResponse>>.Success(data));
    }

    /// <summary>AI'a verilen kayıtların toplam uzunluğu ve sınırı; sınırı olmayan uygulamada veri boş döner.</summary>
    [HttpPost("capacity")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseCapacityResponse?>>> GetCapacityAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetCapacityAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseCapacityResponse?>.Success(data));
    }

    /// <summary>Kayıt ekler; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseEntryResponse>>> CreateAsync([FromBody] CreateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseEntryResponse>.Success(data));
    }

    /// <summary>Kaydı günceller; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [HttpPost("update")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseEntryResponse>>> UpdateAsync([FromBody] UpdateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseEntryResponse>.Success(data));
    }

    /// <summary>Kaydı siler; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync([FromBody] KnowledgeBaseEntryIdRequest request, CancellationToken cancellationToken)
    {
        await _knowledgeBaseService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
