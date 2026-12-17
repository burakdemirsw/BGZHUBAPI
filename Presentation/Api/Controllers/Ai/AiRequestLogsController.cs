using System.Security.Claims;
using Ai.Application.DTOs.AiRequestLog;
using Application.DTOs.Common;
using Application.DTOs.RoleUser;
using Application.Services;
using Api.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// AI istek logları ve raporlama endpoint'leri.
/// Loglarda müşteri soruları ve ERP verisi bulunur: kullanıcı yalnız kendi şirketinin loglarını görür; başka şirkete
/// bakmak ve log silmek (kullanım kotası loglardan sayılır) yalnız Sistem Yöneticisi'ne açıktır. Maliyet alanları da
/// yalnız ona dolu döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("AI Kullanımı")]
[Route("api/[controller]")]
public class AiRequestLogsController : ControllerBase
{
    private readonly IAiRequestLogService _aiRequestLogService;
    private readonly ICompanyAccessService _companyAccess;
    private readonly IRoleUserService _roleUserService;
    private readonly IAiAppUsageReportService _appUsageReportService;

    public AiRequestLogsController(
        IAiRequestLogService aiRequestLogService,
        ICompanyAccessService companyAccess,
        IRoleUserService roleUserService,
        IAiAppUsageReportService appUsageReportService)
    {
        _appUsageReportService = appUsageReportService;
        _aiRequestLogService = aiRequestLogService;
        _companyAccess = companyAccess;
        _roleUserService = roleUserService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    // Sistem Yöneticisi için istenen şirket (boşsa hepsi), diğerleri için kendi şirketi
    private Task<Guid?> ResolveCompanyScopeAsync(Guid? requestedCompanyId, CancellationToken cancellationToken) =>
        _companyAccess.ResolveCompanyScopeAsync(CurrentUserId, requestedCompanyId, cancellationToken);

    private async Task<AiReportFilterRequest> ScopeFilterAsync(AiReportFilterRequest filter, CancellationToken cancellationToken) =>
        filter with { CompanyId = await ResolveCompanyScopeAsync(filter.CompanyId, cancellationToken) };

    // AI maliyeti yalnız Sistem Yöneticisi'ne döner; diğer kullanıcıların log ve raporlarında maliyet alanları boştur
    private Task<bool> CanViewCostsAsync(CancellationToken cancellationToken) =>
        _roleUserService.IsInRoleAsync(CurrentUserId, RoleNames.SystemAdmin, cancellationToken);

    private async Task<List<AiRequestLogSummaryResponse>> HideCostsAsync(List<AiRequestLogSummaryResponse> logs, CancellationToken cancellationToken) =>
        await CanViewCostsAsync(cancellationToken) ? logs : logs.Select(log => log.WithoutCosts()).ToList();

    /// <summary>
    /// Oturumdaki kullanıcının logları yönetip yönetemeyeceğini (bütün şirketler, silme) döner; ekran Sil düğmesini buna
    /// göre gösterir (API de bunu zorlar).
    /// </summary>
    [HttpGet("access")]
    public async Task<ActionResult<ApiResponse<AiRequestLogAccessResponse>>> GetAccessAsync(CancellationToken cancellationToken)
    {
        var canManage = await _roleUserService.IsInRoleAsync(CurrentUserId, RoleNames.SystemAdmin, cancellationToken);
        return Ok(ApiResponse<AiRequestLogAccessResponse>.Success(new AiRequestLogAccessResponse(canManage)));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CRUD ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// AI istek loglarını sayfalanmış olarak getirir (Sistem Yöneticisi dışındakilere yalnız kendi şirketininkiler).
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<AiRequestLogSummaryResponse>>>> GetPagedAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyScopeAsync(null, cancellationToken);
        var data = await _aiRequestLogService.GetPagedAsync(request, companyId);
        data = data with { Items = await HideCostsAsync(data.Items, cancellationToken) };
        return Ok(ApiResponse<PagedResult<AiRequestLogSummaryResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre AI istek logu getirir (detaylı - request/response body dahil). Başka şirketin logu bulunamadı döner.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<AiRequestLogResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyScopeAsync(null, cancellationToken);
        var data = await _aiRequestLogService.GetByIdAsync(id, companyId);
        if (!await CanViewCostsAsync(cancellationToken))
            data = data.WithoutCosts();
        return Ok(ApiResponse<AiRequestLogResponse>.Success(data));
    }

    /// <summary>
    /// Company'ye ait AI istek loglarını getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetByCompanyIdAsync(Guid companyId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
        var data = await _aiRequestLogService.GetByCompanyIdAsync(companyId, limit);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(await HideCostsAsync(data, cancellationToken)));
    }

    /// <summary>
    /// Conversation'a ait AI istek loglarını getirir (başka şirketin konuşmasıysa boş liste). Maliyet alanları yalnız
    /// Sistem Yöneticisi'ne dolu gelir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var companyId = await ResolveCompanyScopeAsync(null, cancellationToken);
        var data = await _aiRequestLogService.GetByConversationIdAsync(conversationId, companyId);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(await HideCostsAsync(data, cancellationToken)));
    }

    /// <summary>
    /// Başarısız AI istek loglarını getirir.
    /// </summary>
    [HttpGet("failed/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<AiRequestLogSummaryResponse>>>> GetFailedLogsAsync(Guid companyId, [FromQuery] int limit = 100, CancellationToken cancellationToken = default)
    {
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
        var data = await _aiRequestLogService.GetFailedLogsAsync(companyId, limit);
        return Ok(ApiResponse<List<AiRequestLogSummaryResponse>>.Success(await HideCostsAsync(data, cancellationToken)));
    }

    /// <summary>
    /// AI istek logunu siler (yalnız Sistem Yöneticisi: kullanım kotası bu loglardan sayılır).
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _aiRequestLogService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("AI istek logu başarıyla silindi."));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // RAPOR ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// AI kullanım raporu - toplam istek, başarı oranı, token kullanımı, model bazlı ve günlük dağılım. Maliyet alanları
    /// yalnız Sistem Yöneticisi'ne dolu gelir.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme (yalnız Sistem Yöneticisi; diğerleri her zaman kendi şirketini görür)
    /// - startDate: Başlangıç tarihi (örn: 2024-01-01)
    /// - endDate: Bitiş tarihi (örn: 2024-12-31)
    /// - model: Model bazlı filtreleme (örn: gpt-4o)
    /// - source: Kaynak (ai-chat, mq-draft, mq-auto-answer, mq-test, mq-knowledge)
    /// </remarks>
    [HttpGet("reports/usage")]
    public async Task<ActionResult<ApiResponse<AiUsageReportResponse>>> GetUsageReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetUsageReportAsync(await ScopeFilterAsync(filter, cancellationToken));
        if (!await CanViewCostsAsync(cancellationToken))
            data = data.WithoutCosts();
        return Ok(ApiResponse<AiUsageReportResponse>.Success(data));
    }

    /// <summary>
    /// Uygulama bazında AI kullanımı: toplam, uygulamalar (içindeki ekran / iş dökümüyle), günlük seyir. Sistem
    /// Yöneticisi'ne ayrıca şirket dökümü ve maliyet döner; diğer kullanıcılar yalnız kendi şirketini, maliyetsiz görür.
    /// </summary>
    [AiAction("ai_usage.get_app_report", AiAppActionKind.Read, "Uygulamalara göre AI kullanımı (istek sayısı, kredi) ve günlük seyri; tarih aralığıyla.", MenuUrl = MenuUrls.AiUsage)]
    [HttpPost("reports/apps")]
    public async Task<ActionResult<ApiResponse<AiAppUsageReportResponse>>> GetAppUsageReportAsync([FromBody] AiAppUsageReportRequest request, CancellationToken cancellationToken)
    {
        var data = await _appUsageReportService.GetReportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<AiAppUsageReportResponse>.Success(data));
    }

    /// <summary>
    /// Tek sohbetin / sorunun AI maliyeti: toplam ve istek istek döküm (AI Sohbet, Soru &amp; Cevap Merkezi, Web Sitesi AI
    /// Asistanı). Maliyet yalnız Sistem Yöneticisi'ne gösterilir.
    /// </summary>
    [HttpPost("reports/record")]
    [SystemAdminRequired]
    public async Task<ActionResult<ApiResponse<AiRecordUsageResponse>>> GetRecordUsageAsync([FromBody] AiRecordUsageRequest request, CancellationToken cancellationToken)
    {
        var data = await _appUsageReportService.GetRecordUsageAsync(request, cancellationToken);
        return Ok(ApiResponse<AiRecordUsageResponse>.Success(data));
    }

    /// <summary>
    /// AI hata raporu - toplam hata, status code bazlı dağılım, son hatalar.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme (yalnız Sistem Yöneticisi; diğerleri her zaman kendi şirketini görür)
    /// - startDate: Başlangıç tarihi
    /// - endDate: Bitiş tarihi
    /// - model: Model bazlı filtreleme
    /// - source: Kaynak (ai-chat, mq-draft, mq-auto-answer, mq-test, mq-knowledge)
    /// </remarks>
    [HttpGet("reports/errors")]
    public async Task<ActionResult<ApiResponse<AiErrorReportResponse>>> GetErrorReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetErrorReportAsync(await ScopeFilterAsync(filter, cancellationToken));
        return Ok(ApiResponse<AiErrorReportResponse>.Success(data));
    }

    /// <summary>
    /// AI maliyet raporu - toplam maliyet, model bazlı ve günlük maliyet dağılımı. Maliyet alanları yalnız Sistem
    /// Yöneticisi'ne dolu gelir; diğer kullanıcılara istek ve token sayıları döner.
    /// </summary>
    /// <remarks>
    /// Filtreler:
    /// - companyId: Firma bazlı filtreleme (yalnız Sistem Yöneticisi; diğerleri her zaman kendi şirketini görür)
    /// - startDate: Başlangıç tarihi
    /// - endDate: Bitiş tarihi
    /// - model: Model bazlı filtreleme
    /// - source: Kaynak (ai-chat, mq-draft, mq-auto-answer, mq-test, mq-knowledge)
    /// </remarks>
    [HttpGet("reports/costs")]
    public async Task<ActionResult<ApiResponse<AiCostReportResponse>>> GetCostReportAsync([FromQuery] AiReportFilterRequest filter, CancellationToken cancellationToken)
    {
        var data = await _aiRequestLogService.GetCostReportAsync(await ScopeFilterAsync(filter, cancellationToken));
        if (!await CanViewCostsAsync(cancellationToken))
            data = data.WithoutCosts();
        return Ok(ApiResponse<AiCostReportResponse>.Success(data));
    }
}
