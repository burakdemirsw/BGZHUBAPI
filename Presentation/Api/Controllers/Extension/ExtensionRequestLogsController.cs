using Application.DTOs.Common;
using Extension.Application.DTOs.ExtensionRequestLog;
using Extension.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Extension;

/// <summary>
/// Extension (pazaryeri, website, kargo, Nebim) dış API çağrı logları ve kullanım raporu.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class ExtensionRequestLogsController : ControllerBase
{
    private readonly IExtensionRequestLogService _extensionRequestLogService;

    public ExtensionRequestLogsController(IExtensionRequestLogService extensionRequestLogService)
    {
        _extensionRequestLogService = extensionRequestLogService;
    }

    // ══════════════════════════════════════
    //  LOGS
    // ══════════════════════════════════════

    /// <summary>
    /// Logları şirket/sağlayıcı/tool/başarı/konuşma/tarih filtresiyle sayfalı listeler (JSON gövdeleri olmadan).
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ExtensionRequestLogSummaryResponse>>>> GetPagedAsync([FromBody] ExtensionRequestLogPagedRequest request, CancellationToken cancellationToken)
    {
        var data = await _extensionRequestLogService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ExtensionRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Logu request/response JSON'u ile getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ExtensionRequestLogResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _extensionRequestLogService.GetByIdAsync(id);
        return Ok(ApiResponse<ExtensionRequestLogResponse>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait extension çağrılarını en yeni önce getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ExtensionRequestLogSummaryResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _extensionRequestLogService.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<ExtensionRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Şirketin başarısız son extension çağrılarını getirir.
    /// </summary>
    [HttpGet("failed/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ExtensionRequestLogSummaryResponse>>>> GetFailedLogsAsync(Guid companyId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var data = await _extensionRequestLogService.GetFailedLogsAsync(companyId, limit);
        return Ok(ApiResponse<List<ExtensionRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Logu siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _extensionRequestLogService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Extension istek logu başarıyla silindi."));
    }

    // ══════════════════════════════════════
    //  REPORT
    // ══════════════════════════════════════

    /// <summary>
    /// Extension kullanım raporu: çağrı sayısı, hata oranı ve ortalama süre; sağlayıcı, tool ve gün kırılımında.
    /// </summary>
    /// <remarks>
    /// Filtreler: companyId, startDate, endDate, providerCode (örn: trendyol).
    /// </remarks>
    [HttpGet("reports/usage")]
    public async Task<ActionResult<ApiResponse<ExtensionUsageReportResponse>>> GetUsageReportAsync([FromQuery] ExtensionReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _extensionRequestLogService.GetUsageReportAsync(filter);
        return Ok(ApiResponse<ExtensionUsageReportResponse>.Success(data));
    }
}
