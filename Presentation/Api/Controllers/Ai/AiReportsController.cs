using System.Security.Claims;
using Ai.Application.DTOs.Chat;
using Ai.Application.DTOs.Report;
using Ai.Application.Services;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI Sohbet'in özel raporları: kaydetme, çalıştırma, Excel, mail ile gönderme ve zamanlama. Şirket ve raporun tarifi
/// istekten alınmaz; şirket token'daki kullanıcıdan, tarif sohbet yanıtının kaydından okunur (yetki serviste).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class AiReportsController(IAiReportService reportService, IAiReportMailService mailService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sohbet yanıtındaki rapor ya da listenin kaydetme penceresindeki ilk değerleri.</summary>
    [HttpPost("message/draft")]
    public async Task<ActionResult<ApiResponse<AiReportDraftResponse>>> GetDraftAsync([FromBody] AiReportMessageRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportDraftResponse>.Success(await reportService.GetDraftAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Sohbet yanıtındaki özel raporun Excel dosyası; kaydetmek gerekmez.</summary>
    [HttpPost("message/excel")]
    public async Task<ActionResult<ApiResponse<AiChatExportFile>>> ExportMessageAsync([FromBody] AiReportMessageRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatExportFile>.Success(await reportService.ExportMessageAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Sohbet yanıtındaki raporu ya da listeyi özel rapor olarak kaydeder.</summary>
    [HttpPost("save")]
    public async Task<ActionResult<ApiResponse<AiReportResponse>>> SaveAsync([FromBody] SaveAiReportRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportResponse>.Success(await reportService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Kullanıcının raporları ve şirketinde paylaşılanlar.</summary>
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<List<AiReportResponse>>>> GetReportsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<AiReportResponse>>.Success(await reportService.GetReportsAsync(CurrentUserId, cancellationToken)));

    /// <summary>AI Sohbet'te "/" yazınca listelenen kısayollar: kullanıcının kendileri ve şirketinde paylaşılanlar.</summary>
    [HttpGet("shortcuts")]
    public async Task<ActionResult<ApiResponse<List<AiReportShortcutResponse>>>> GetShortcutsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<AiReportShortcutResponse>>.Success(await reportService.GetShortcutsAsync(CurrentUserId, cancellationToken)));

    /// <summary>Raporun AI Sohbet kısayolunu değiştirir; boş değer kaldırır. Yalnız raporu yazan.</summary>
    [HttpPost("command/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportResponse>>> SetCommandAsync(Guid id, [FromBody] SetAiReportCommandRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportResponse>.Success(await reportService.SetCommandAsync(CurrentUserId, id, request, cancellationToken)));

    [HttpGet("get/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportResponse>>> GetReportAsync(Guid id, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportResponse>.Success(await reportService.GetReportAsync(CurrentUserId, id, cancellationToken)));

    /// <summary>Ad, açıklama, dönem ve paylaşımı günceller; yalnız raporu yazan.</summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportResponse>>> UpdateAsync(Guid id, [FromBody] UpdateAiReportRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportResponse>.Success(await reportService.UpdateAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Raporu zamanlamalarıyla birlikte siler; yalnız raporu yazan.</summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await reportService.DeleteAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>Kaynak listeleri okuyup raporu hesaplar; uzun dönemde bir iki dakika sürebilir.</summary>
    [HttpPost("run/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportResultResponse>>> RunAsync(Guid id, [FromBody] RunAiReportRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportResultResponse>.Success(await reportService.RunAsync(CurrentUserId, id, request, cancellationToken)));

    [HttpPost("excel/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiChatExportFile>>> ExportAsync(Guid id, [FromBody] RunAiReportRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiChatExportFile>.Success(await reportService.ExportAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Alıcı olarak önerilen şirket kullanıcıları.</summary>
    [HttpGet("recipients")]
    public async Task<ActionResult<ApiResponse<List<AiReportRecipientResponse>>>> GetRecipientsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<AiReportRecipientResponse>>.Success(await mailService.GetRecipientsAsync(CurrentUserId, cancellationToken)));

    /// <summary>Raporu hazırlayıp her alıcıya ayrı mail olarak gönderir.</summary>
    [HttpPost("send/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportDeliveryResponse>>> SendAsync(Guid id, [FromBody] SendAiReportRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportDeliveryResponse>.Success(await mailService.SendAsync(CurrentUserId, id, request, cancellationToken)));

    [HttpGet("deliveries/{id:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiReportDeliveryResponse>>>> GetDeliveriesAsync(Guid id, CancellationToken cancellationToken)
        => Ok(ApiResponse<List<AiReportDeliveryResponse>>.Success(await mailService.GetDeliveriesAsync(CurrentUserId, id, cancellationToken)));

    /// <summary>Rapora mail zamanlaması ekler ya da var olanı (<c>ScheduleId</c>) değiştirir; yalnız raporu yazan.</summary>
    [HttpPost("schedule/{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiReportScheduleResponse>>> SaveScheduleAsync(Guid id, [FromBody] SaveAiReportScheduleRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<AiReportScheduleResponse>.Success(await mailService.SaveScheduleAsync(CurrentUserId, id, request, cancellationToken)));

    [HttpPost("schedule/delete/{id:guid}/{scheduleId:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteScheduleAsync(Guid id, Guid scheduleId, CancellationToken cancellationToken)
    {
        await mailService.DeleteScheduleAsync(CurrentUserId, id, scheduleId, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
