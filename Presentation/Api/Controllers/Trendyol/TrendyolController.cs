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
    [HttpPost("test-connection")]
    public async Task<ActionResult<ApiResponse<bool>>> TestTrendyolAsync([FromBody] TrendyolTestConnectionRequest request)
    {
        var ok = await _trendyolService.TestTrendyolAsync(request.IntegrationUserId, request.CompanyId);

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
    [HttpPost("questions")]
    public async Task<ActionResult<ApiResponse<TrendyolQuestionsPagedResponse>>> GetQuestionsAsync([FromBody] TrendyolQuestionsFilterRequest request)
    {
        var result = await _trendyolService.GetQuestionsAsync(request);

        return Ok(ApiResponse<TrendyolQuestionsPagedResponse>.Success(result, (int)result.TotalElements));
    }

    /// <summary>
    /// Trendyol müşteri sorusunu ID ile çeker.
    /// </summary>
    [HttpPost("questions/get-by-id")]
    public async Task<ActionResult<ApiResponse<TrendyolQuestionDto>>> GetQuestionByIdAsync([FromBody] TrendyolGetQuestionByIdRequest request)
    {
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

    // ══════════════════════════════════════
    //  PRODUCTS - ÜRÜN İŞLEMLERİ
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol mağaza ürünlerini filtreli olarak çeker.
    /// Tarih parametreleri Unix timestamp (milisaniye) formatındadır.
    /// Sayfa numarası maksimum 2500 olabilir.
    /// </summary>
    [HttpPost("products")]
    public async Task<ActionResult<ApiResponse<TrendyolProductsPagedResponse>>> FilterProductsAsync([FromBody] TrendyolFilterProductsRequest request)
    {
        var result = await _trendyolService.FilterProductsAsync(request);

        return Ok(ApiResponse<TrendyolProductsPagedResponse>.Success(result, (int)result.TotalElements));
    }

    /// <summary>
    /// Trendyol ürünlerini DB'ye senkronize eder.
    /// Tüm sayfaları otomatik çeker, Barcode bazlı eşleşme yapar.
    /// Yeni ürün ekler, mevcut olanları günceller, stok değişimlerini takip eder.
    /// </summary>
    [HttpPost("sync-products")]
    public async Task<ActionResult<ApiResponse<TrendyolSyncProductsResponse>>> SyncProductsAsync([FromBody] TrendyolSyncProductsRequest request)
    {
        var result = await _trendyolService.SyncProductsAsync(request);

        return Ok(ApiResponse<TrendyolSyncProductsResponse>.Success(result, result.TotalFetched));
    }

    /// <summary>
    /// Trendyol ürünleri ile DB'deki ürünleri karşılaştırarak senkronizasyon sağlık durumunu döner.
    /// Toplam ürün sayısı, DB'deki ürün sayısı, eksik ürünler ve embedding durumu bilgisi verir.
    /// </summary>
    [HttpPost("product-health")]
    public async Task<ActionResult<ApiResponse<TrendyolProductSyncHealthResponse>>> GetProductSyncHealthAsync([FromBody] TrendyolProductSyncHealthRequest request)
    {
        var result = await _trendyolService.GetProductSyncHealthAsync(request);

        return Ok(ApiResponse<TrendyolProductSyncHealthResponse>.Success(result));
    }

    /// <summary>
    /// Trendyol ürünlerini DB'ye senkronize eder ve ardından embedding eksik ürünleri indexler.
    /// Tam pipeline: Sync + Index.
    /// </summary>
    [HttpPost("sync-and-report-products")]
    public async Task<ActionResult<ApiResponse<TrendyolSyncProductsResponse>>> SyncAndReportProductsAsync([FromBody] TrendyolSyncProductsRequest request)
    {
        var result = await _trendyolService.SyncAndReportProductsAsync(request);

        return Ok(ApiResponse<TrendyolSyncProductsResponse>.Success(result, result.TotalFetched));
    }

    // ══════════════════════════════════════
    //  ORDERS - SİPARİŞ İŞLEMLERİ
    // ══════════════════════════════════════

    /// <summary>
    /// Trendyol sipariş paketlerini filtreli olarak çeker.
    /// Tarih parametreleri Unix timestamp (milisaniye) formatındadır.
    /// Maksimum sayfa boyutu 200'dür.
    /// </summary>
    [HttpPost("orders")]
    public async Task<ActionResult<ApiResponse<TrendyolShipmentPackagesPagedResponse>>> GetShipmentPackagesAsync([FromBody] TrendyolShipmentPackagesFilterRequest request)
    {
        var result = await _trendyolService.GetShipmentPackagesAsync(request);

        return Ok(ApiResponse<TrendyolShipmentPackagesPagedResponse>.Success(result, (int)result.TotalElements));
    }
}
