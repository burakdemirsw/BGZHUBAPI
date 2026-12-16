using System.Security.Claims;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI hafızası: AI'ın kullanıcının kararlarından yazdığı notlar (AI Sohbet Ayarlar → Hafıza). Kayıtları AI sohbette kendisi
/// yazar; bu uçlar listeler, düzeltir, kapatır ve siler. Şirket ve kullanıcı istekten alınmaz, token'daki kullanıcıdır: firma
/// hafızasını şirketteki herkes, kişisel hafızayı yalnız sahibi görür ve değiştirir (yetki serviste).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiMemoryController(IAiMemoryService memoryService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Şirketin firma hafızası ve kullanıcının kişisel hafızası.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<AiMemoryResponse>>>> GetListAsync([FromBody] AiMemoryAppRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<List<AiMemoryResponse>>.Success(await memoryService.GetListAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Başlığı, metni, nedeni ve aktifliği günceller.</summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiMemoryResponse>>> UpdateAsync(Guid id, [FromBody] UpdateAiMemoryRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiMemoryResponse>.Success(await memoryService.UpdateAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Kaydı siler (cevabın altındaki "Geri al" da bunu çağırır).</summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await memoryService.DeleteAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
