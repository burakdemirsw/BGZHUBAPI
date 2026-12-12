using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>AI Sohbet yanıtlarındaki listelerin Excel'e aktarılması.</summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ConversationExportsController(IAiChatExportService exportService) : ControllerBase
{
    /// <summary>
    /// Yanıttaki listeyi bütün kayıtlarıyla okuyup Excel dosyası döner. Dosya sunucuda saklanmaz.
    /// </summary>
    [HttpPost("excel")]
    public async Task<ActionResult<ApiResponse<AiChatExportFile>>> ExportExcelAsync(
        [FromBody] AiChatExportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await exportService.ExportAsync(GetUserIdFromClaims(), request, cancellationToken);
        return Ok(ApiResponse<AiChatExportFile>.Success(data));
    }

    private Guid GetUserIdFromClaims()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("userId")?.Value;

        return Guid.TryParse(userIdClaim, out var userId)
            ? userId
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");
    }
}
