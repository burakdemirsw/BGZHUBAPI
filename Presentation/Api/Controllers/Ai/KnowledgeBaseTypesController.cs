using System.Security.Claims;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Ortak bilgi bankası tipleri: Bilgi Bankası ekranı uygulamasının ve ortak tipleri, tip yönetimi bütün tipleri görür. Liste herkese açık (kayıt sayısı yalnız
/// Sistem Yöneticisi'ne dolu); ekleme, değiştirme ve silme yalnız Sistem Yöneticisi.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class KnowledgeBaseTypesController : ControllerBase
{
    private readonly IKnowledgeBaseTypeService _typeService;

    public KnowledgeBaseTypesController(IKnowledgeBaseTypeService typeService)
    {
        _typeService = typeService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamada geçen tipler (pasifler dahil); uygulama verilmezse bütün tipler.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<KnowledgeBaseTypeDetailResponse>>>> GetTypesAsync([FromBody] KnowledgeBaseTypeListRequest request, CancellationToken cancellationToken)
    {
        var data = await _typeService.GetTypesAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<KnowledgeBaseTypeDetailResponse>>.Success(data));
    }

    /// <summary>Tip ekler.</summary>
    [SystemAdminRequired]
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseTypeDetailResponse>>> CreateAsync([FromBody] CreateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken)
    {
        var data = await _typeService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseTypeDetailResponse>.Success(data));
    }

    /// <summary>Tipi günceller.</summary>
    [SystemAdminRequired]
    [HttpPost("update")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseTypeDetailResponse>>> UpdateAsync([FromBody] UpdateKnowledgeBaseTypeRequest request, CancellationToken cancellationToken)
    {
        var data = await _typeService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseTypeDetailResponse>.Success(data));
    }

    /// <summary>Tipi siler; sistem tipi ve kaydı olan tip silinmez.</summary>
    [SystemAdminRequired]
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync([FromBody] KnowledgeBaseTypeIdRequest request, CancellationToken cancellationToken)
    {
        await _typeService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
