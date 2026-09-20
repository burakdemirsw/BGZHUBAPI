using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI istek logları ve raporlama endpoint'leri.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class AiRequestLogsController : ControllerBase
{
    private readonly IAiRequestLogService _aiRequestLogService;

    public AiRequestLogsController(IAiRequestLogService aiRequestLogService)
    {
        _aiRequestLogService = aiRequestLogService;
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CRUD ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// AI istek loglarını sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiRequestLogSummaryResponse>>>> GetPagedAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<AiRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre AI istek logu getirir (detaylı - request/response body dahil).
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiRequestLogResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetByIdAsync(id);
        return Ok(ApiResponse<AiRequestLogResponse>.Success(data));
    }

    /// <summary>
    /// Company'ye ait AI istek loglarını getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetByCompanyIdAsync(Guid companyId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var data = await _aiRequestLogService.GetByCompanyIdAsync(companyId, limit);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Conversation'a ait AI istek loglarını getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Başarısız AI istek loglarını getirir.
    /// </summary>
    [HttpGet("failed/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetFailedLogsAsync(Guid companyId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        var data = await _aiRequestLogService.GetFailedLogsAsync(companyId, limit);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// AI istek logunu siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiRequestLogService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI istek logu başarıyla silindi."));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // RAPOR ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// AI kullanım raporu - toplam istek, başarı oranı, token kullanımı, model bazlı ve günlük dağılım.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme
    /// - startDate: Başlangıç tarihi (örn: 2024-01-01)
    /// - endDate: Bitiş tarihi (örn: 2024-12-31)
    /// - model: Model bazlı filtreleme (örn: gpt-4o)
    /// </remarks>
    [HttpGet("reports/usage")]
    public async Task<ActionResult<ApiResponse<AiUsageReportResponse>>> GetUsageReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetUsageReportAsync(filter);
        return Ok(ApiResponse<AiUsageReportResponse>.Success(data));
    }

    /// <summary>
    /// AI hata raporu - toplam hata, status code bazlı dağılım, son hatalar.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme
    /// - startDate: Başlangıç tarihi
    /// - endDate: Bitiş tarihi
    /// - model: Model bazlı filtreleme
    /// </remarks>
    [HttpGet("reports/errors")]
    public async Task<ActionResult<ApiResponse<AiErrorReportResponse>>> GetErrorReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetErrorReportAsync(filter);
        return Ok(ApiResponse<AiErrorReportResponse>.Success(data));
    }

    /// <summary>
    /// AI maliyet raporu - toplam maliyet, model bazlı ve günlük maliyet dağılımı.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme
    /// - startDate: Başlangıç tarihi
    /// - endDate: Bitiş tarihi
    /// - model: Model bazlı filtreleme
    /// </remarks>
    [HttpGet("reports/costs")]
    public async Task<ActionResult<ApiResponse<AiCostReportResponse>>> GetCostReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetCostReportAsync(filter);
        return Ok(ApiResponse<AiCostReportResponse>.Success(data));
    }
}
