using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet → Nebim → Özel Sorgular: AI'ın Nebim için yazdığı ve kullanıcının kaydettirdiği sorgular. Kullanıcı yalnız kendi şirketinin
/// sorgularını görür, kapatır ve siler. Bütün uçlar (SQL metnini okumak dahil) Özel Sorgular menüsü olan role açıktır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[MenuAccessRequired(MenuUrls.AiChatCustomQueries)]
[ApiController]
[Route("api/[controller]")]
public class NebimCustomQueriesController(INebimCustomQueryService queryService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Şirketin özel sorguları, en yeni önce.</summary>
    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<NebimCustomQueryResponse>>>> GetListAsync(CancellationToken cancellationToken)
    {
        var data = await queryService.GetListAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<NebimCustomQueryResponse>>.Success(data));
    }

    /// <summary>Sorgunun SQL metni.</summary>
    [HttpGet("{id:guid}/sql")]
    public async Task<ActionResult<ApiResponse<NebimCustomQuerySqlResponse>>> GetSqlAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await queryService.GetSqlAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<NebimCustomQuerySqlResponse>.Success(data));
    }

    /// <summary>Sorguyu sohbette kullanıma açar / kapatır.</summary>
    [HttpPost("{id:guid}/active")]
    public async Task<ActionResult<ApiResponse<object>>> SetActiveAsync(Guid id, [FromBody] SetNebimCustomQueryActiveRequest request, CancellationToken cancellationToken)
    {
        await queryService.SetActiveAsync(CurrentUserId, id, request.IsActive, cancellationToken);
        return Ok(ApiResponse<object>.NoContent(request.IsActive ? "Sorgu açıldı." : "Sorgu kapatıldı."));
    }

    /// <summary>Sorguyu siler; kayıtlı bir raporun okuduğu sorgu silinmez (409).</summary>
    [HttpPost("{id:guid}/delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await queryService.DeleteAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Sorgu silindi."));
    }
}
