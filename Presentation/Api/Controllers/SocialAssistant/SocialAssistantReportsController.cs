using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.SocialAssistant;

/// <summary>
/// Panel: Sosyal Medya AI Asistanı'nın raporu (Genel Bakış'taki kutu). Instagram ve WhatsApp yazışmaları, AI / temsilci payı,
/// cevap bekleyenler, kanallara göre dağılım ve günlük seyir. Mesajlar Sohbetler'dedir; görebilen de oradaki gibi belirlenir
/// (gizli `/social-assistant/conversations` menüsü). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("SOCIAL_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class SocialAssistantReportsController(IInboxDirectReportService reportService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Dönemin özeti; tarih verilmezse son 30 gün.</summary>
    [MenuAccessRequired(MenuUrls.SocialAssistantConversations)]
    [HttpPost("summary")]
    public async Task<ActionResult<ApiResponse<InboxDirectReportResponse>>> GetReportAsync(
        [FromBody] InboxDirectReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetReportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<InboxDirectReportResponse>.Success(data));
    }
}
