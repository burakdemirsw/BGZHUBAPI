using Application.DTOs.Common;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi: pazaryeri sorularının kendi tablolarımıza (dbo.MarketplaceQuestions / Answers) aktarımı
/// ve aktarılan soruların ekran uçları (platform paneli, platform bazında liste, soru detayı).
/// Sağlayıcıya canlı giden soru uçları <c>ExtensionController</c>'dadır; bu controller yalnızca kendi tablolarımızla çalışır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/marketplace-questions")]
public class MarketplaceQuestionController : ControllerBase
{
    private readonly IMarketplaceQuestionService _questionService;
    private readonly IMarketplaceQuestionSyncService _syncService;

    public MarketplaceQuestionController(IMarketplaceQuestionService questionService, IMarketplaceQuestionSyncService syncService)
    {
        _questionService = questionService;
        _syncService = syncService;
    }

    // ══════════════════════════════════════
    //  EKRAN
    // ══════════════════════════════════════

    /// <summary>
    /// Platform paneli: şirketin soru aktarılan pazaryerleri, her birinin açık (cevap bekleyen) ve toplam soru sayısı,
    /// ayrıca tüm platformların toplamı.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}/platforms")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionPlatformSummaryResponse>>> GetPlatformsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _questionService.GetPlatformsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionPlatformSummaryResponse>.Success(data, data.Platforms.Count));
    }

    /// <summary>
    /// Veritabanına aktarılmış soruları sayfalı listeler. Platform <c>ProviderCode</c> ile (boşsa tüm platformlar),
    /// sekmeler <c>IsOpen</c> (Bekleyen) / <c>StatusCode</c> (ANSWERED, CLOSED …) ile, arama <c>SearchTerm</c> ile süzülür;
    /// en yeni soru başa gelir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketplaceQuestionListItemResponse>>>> GetPagedAsync([FromBody] MarketplaceQuestionListRequest request, CancellationToken cancellationToken)
    {
        var data = await _questionService.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<MarketplaceQuestionListItemResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Soru detayı: soru, ürün, müşteri, platform bilgisi ve cevaplar.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionDetailResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _questionService.GetByIdAsync(id, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionDetailResponse>.Success(data));
    }

    /// <summary>
    /// Normalize soru durumları (sekme / filtre için).
    /// </summary>
    [HttpGet("statuses")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionStatusResponse>>>> GetStatusesAsync(CancellationToken cancellationToken)
    {
        var data = await _questionService.GetStatusesAsync(cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionStatusResponse>>.Success(data, data.Count));
    }

    // ══════════════════════════════════════
    //  AKTARIM (SENKRON)
    // ══════════════════════════════════════

    /// <summary>
    /// Soru aktarımı desteklenen sağlayıcıları listeler (sync'teki ProviderCode seçimi için).
    /// companyId verilirse şirketin extension kaydı ve aktifliği de döner.
    /// </summary>
    [HttpGet("providers")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionProviderResponse>>>> GetProvidersAsync([FromQuery] Guid? companyId, CancellationToken cancellationToken)
    {
        var data = await _syncService.GetProvidersAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionProviderResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Şirketin (isteğe bağlı tek pazaryerinin) sorularını sağlayıcıdan çekip kendi tablolarımıza yazar. Tarih verilmezse
    /// kaldığı yerden devam eder; verilirse o aralık (en fazla 7 gün, EndDate boşsa şimdiye kadar) taranır ve kaldığı yer değişmez.
    /// </summary>
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionSyncResult>>>> SyncAsync([FromBody] MarketplaceQuestionSyncRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.SyncCompanyAsync(request, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionSyncResult>>.Success(data, data.Count));
    }

    /// <summary>
    /// Şirket + pazaryeri bazında senkron durumlarını sayfalı listeler (CompanyId boşsa tüm şirketler).
    /// </summary>
    [HttpPost("sync-states/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketplaceQuestionSyncStateResponse>>>> GetSyncStatesPagedAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.GetSyncStatesPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<MarketplaceQuestionSyncStateResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Şirket + pazaryeri senkronunu açar/kapatır ve çalışma aralığını değiştirir.
    /// </summary>
    [HttpPut("sync-states/{companyExtensionId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateSyncStateAsync(Guid companyExtensionId, [FromBody] UpdateMarketplaceQuestionSyncStateRequest request, CancellationToken cancellationToken)
    {
        await _syncService.UpdateSyncStateAsync(companyExtensionId, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Senkron durumu güncellendi."));
    }
}
