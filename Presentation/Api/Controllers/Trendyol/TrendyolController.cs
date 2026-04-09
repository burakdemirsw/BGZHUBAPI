using Api.Common.Models;
using Application.DTOs.Integration;
using Application.DTOs.Trendyol;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Trendyol;

/// <summary>
/// Trendyol entegrasyon işlemleri controller'ı.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class TrendyolController : ControllerBase
{
    private readonly IIntegrationService _integrationService;
    private readonly ITrendyolService _trendyolService;

    public TrendyolController(
        IIntegrationService integrationService,
        ITrendyolService trendyolService)
    {
        _integrationService = integrationService;
        _trendyolService = trendyolService;
    }

    /// <summary>
    /// Trendyol entegrasyonunu bağlar.
    /// IntegrationUser, UserSocialMediaAccount, UserIntegrationUserSocialMediaAccount oluşturur.
    /// IntegrationProperties (SupplierId, ApiKey, ApiSecret) kaydeder.
    /// </summary>
    /// <param name="request">Trendyol bağlantı isteği</param>
    /// <returns>Oluşturulan kayıtların ID'leri</returns>
    [HttpPost("connect-trendyol")]
    public async Task<ActionResult<ApiResponse<ConnectTrendyolResponse>>> ConnectTrendyolAsync([FromBody] ConnectTrendyolRequest request)
    {
        var result = await _integrationService.ConnectTrendyolAsync(request);

        var testOk = await _trendyolService.TestTrendyolAsync(result.IntegrationUserId, request.CompanyId);
        if (!testOk)
        {
            await _integrationService.DeleteIntegrationUserAsync(result.IntegrationUserId);
            return BadRequest(ApiResponse<ConnectTrendyolResponse>.Fail("Trendyol bağlantı testi başarısız. Oluşturulan kayıtlar silindi.", 400));
        }

        return Ok(ApiResponse<ConnectTrendyolResponse>.Created(result));
    }

    /// <summary>
    /// Test endpoint: Trendyol bağlantısını kontrol eder.
    /// </summary>
    [HttpGet("test-connection")]
    public async Task<ActionResult<ApiResponse<bool>>> TestTrendyolAsync([FromQuery] Guid integrationUserId, [FromQuery] Guid companyId)
    {
        var ok = await _trendyolService.TestTrendyolAsync(integrationUserId, companyId);

        if (!ok)
            return BadRequest(ApiResponse<bool>.Fail("Trendyol bağlantı testi başarısız.", 400));

        return Ok(ApiResponse<bool>.Success(true));
    }

    // ══════════════════════════════════════
    //  Q&A - MÜŞTERİ SORULARI
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol müşteri sorularını filtreli olarak çeker.
    /// Tarih parametresi verilmezse son bir haftalık sorular döner.
    /// Maksimum tarih aralığı iki haftadır.
    /// </summary>
    [HttpGet("questions")]
    public async Task<ActionResult<ApiResponse<TrendyolQuestionsPagedResponse>>> GetQuestionsAsync(
        [FromQuery] Guid integrationUserId,
        [FromQuery] Guid companyId,
        [FromQuery] string? barcode = null,
        [FromQuery] int page = 0,
        [FromQuery] int size = 20,
        [FromQuery] long? startDate = null,
        [FromQuery] long? endDate = null,
        [FromQuery] TrendyolQuestionStatus? status = null,
        [FromQuery] TrendyolOrderByField? orderByField = null,
        [FromQuery] TrendyolOrderByDirection? orderByDirection = null)
    {
        var request = new TrendyolQuestionsFilterRequest(
            integrationUserId, companyId, barcode, page, size,
            startDate, endDate, status, orderByField, orderByDirection);

        var result = await _trendyolService.GetQuestionsAsync(request);

        return Ok(ApiResponse<TrendyolQuestionsPagedResponse>.Success(result, (int)result.TotalElements));
    }

    /// <summary>
    /// Trendyol müşteri sorusunu ID ile çeker.
    /// </summary>
    [HttpGet("questions/{questionId:long}")]
    public async Task<ActionResult<ApiResponse<TrendyolQuestionDto>>> GetQuestionByIdAsync(
        long questionId,
        [FromQuery] Guid integrationUserId,
        [FromQuery] Guid companyId)
    {
        var request = new TrendyolGetQuestionByIdRequest(integrationUserId, companyId, questionId);
        var result = await _trendyolService.GetQuestionByIdAsync(request);

        return Ok(ApiResponse<TrendyolQuestionDto>.Success(result));
    }

    /// <summary>
    /// Trendyol müşteri sorusunu cevaplar.
    /// Cevap metni 10-2000 karakter arasında olmalıdır.
    /// Sadece WAITING_FOR_ANSWER statüsündeki sorular cevaplanabilir.
    /// </summary>
    [HttpPost("questions/answer")]
    public async Task<ActionResult<ApiResponse<TrendyolAnswerQuestionResponse>>> AnswerQuestionAsync([FromBody] TrendyolAnswerQuestionRequest request)
    {
        var result = await _trendyolService.AnswerQuestionAsync(request);

        return Ok(ApiResponse<TrendyolAnswerQuestionResponse>.Success(result));
    }

    /// <summary>
    /// Trendyol sorularını çeker, müşteri kaydı açar ve conversation oluşturur.
    /// Her soru için: Customer + CustomerDescription + IntegrationCustomer + Conversation + Message oluşturur.
    /// Daha önce senkronize edilen sorular (PlatformMessageId ile) atlanır.
    /// </summary>
    [HttpPost("sync-questions")]
    public async Task<ActionResult<ApiResponse<TrendyolSyncQuestionsResponse>>> SyncQuestionsAsync([FromBody] TrendyolSyncQuestionsRequest request)
    {
        var result = await _trendyolService.SyncQuestionsAsync(request);

        return Ok(ApiResponse<TrendyolSyncQuestionsResponse>.Success(result, result.TotalQuestionsFetched));
    }
}
