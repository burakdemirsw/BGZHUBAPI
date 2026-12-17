using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet'in dosyaları. Soruya eklenecek dosya soru gönderilmeden yüklenir, kimliği soruyla birlikte (attachmentIds) gönderilir;
/// AI'nın hazırladığı dosya cevabın ekidir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiChatAttachmentsController(
    IAiChatAttachmentService attachmentService,
    IConversationService conversationService) : ControllerBase
{
    // En büyük dosyadan (15 MB) biraz büyük: sınırı az aşan dosya anlaşılır mesaj alsın
    private const int MaxRequestSize = 20 * 1024 * 1024;

    private Guid UserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Dosyayı yükler. Resim, PDF, Excel, CSV, Word ve metin dosyası eklenebilir.</summary>
    [HttpPost("upload")]
    [RequestSizeLimit(MaxRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestSize)]
    public async Task<ActionResult<ApiResponse<AiChatAttachmentResponse>>> UploadAsync(
        [FromForm] UploadAiChatAttachmentFormRequest request, CancellationToken cancellationToken)
    {
        if (request.File is not { Length: > 0 } file)
            throw AppErrors.AiChatAttachmentInvalid("Dosya seçin.");

        var companyId = await conversationService.GetUserCompanyIdAsync(UserId);
        await using var stream = file.OpenReadStream();
        var attachment = await attachmentService.UploadAsync(
            companyId, UserId, new AiChatUploadFile(file.FileName, file.Length, stream), cancellationToken);
        return Ok(ApiResponse<AiChatAttachmentResponse>.Success(attachment));
    }

    /// <summary>Sohbetteki dosyayı ekrandaki adıyla indirir; içerik base64 gelir.</summary>
    [HttpGet("download/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiChatAttachmentFile>>> DownloadAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = await conversationService.GetUserCompanyIdAsync(UserId);
        return Ok(ApiResponse<AiChatAttachmentFile>.Success(await attachmentService.DownloadAsync(companyId, id, cancellationToken)));
    }

    /// <summary>Henüz gönderilmemiş dosyayı siler.</summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await attachmentService.DeletePendingAsync(UserId, id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Dosya silindi."));
    }
}

/// <summary>Yüklenecek dosya.</summary>
public class UploadAiChatAttachmentFormRequest
{
    public IFormFile? File { get; set; }
}
