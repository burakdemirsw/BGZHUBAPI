using Ai.Application.Services;
using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Sms;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı'nın gönderdiği SMS'ler (SMS Raporu ekranı, salt okunur). Şirket istekte gelmez, oturumdaki
/// kullanıcıdan okunur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontSmsReportsController(IStorefrontSmsReportService reportService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Dönemin özeti: toplamlar, günlük seyir, SMS türü, gönderilememe nedenleri, SMS sağlayıcısı.</summary>
    [AiAction("storefront.get_sms_report", AiAppActionKind.Read, "Asistanın gönderdiği SMS’lerin özeti (doğrulama kodu, bildirim): sayılar ve sonuçları.")]
    [HttpPost("summary")]
    public async Task<ActionResult<ApiResponse<StorefrontSmsReportResponse>>> GetReportAsync(
        [FromBody] StorefrontSmsReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetReportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontSmsReportResponse>.Success(data));
    }

    /// <summary>SMS'ler tek tek, yeniden eskiye.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontSmsListResponse>>> GetListAsync(
        [FromBody] StorefrontSmsListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontSmsListResponse>.Success(data));
    }
}
