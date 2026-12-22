using Ai.Application.Services;
using System.Security.Claims;
using Application.DTOs.Common;
using Application.Services;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Services.MarketplaceQuestions;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi: pazaryeri sorularının kendi tablolarımıza (dbo.MarketplaceQuestions / Answers) aktarımı
/// ve aktarılan soruların ekran uçları (platform paneli, platform bazında liste, soru detayı), AI cevap taslağı ve
/// cevabın pazaryerine gönderilmesi. Sağlayıcıya canlı giden diğer soru uçları <c>ExtensionController</c>'dadır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("MARKETPLACE_QUESTIONS")]
[AiActionApp("Soru & Cevap Merkezi")]
[ApiController]
[Route("api/marketplace-questions")]
public class MarketplaceQuestionController : ControllerBase
{
    private readonly IMarketplaceQuestionService _questionService;
    private readonly IMarketplaceQuestionSyncService _syncService;
    private readonly IMarketplaceQuestionAnswerService _answerService;
    private readonly IMarketplaceQuestionAiSettingService _aiSettingService;
    private readonly IMarketplaceQuestionKnowledgeSourceService _knowledgeService;
    private readonly IMarketplaceQuestionAiModelMappingService _modelMappingService;
    private readonly IMarketplaceQuestionReportService _reportService;
    private readonly ICompanyAccessService _companyAccess;

    public MarketplaceQuestionController(
        IMarketplaceQuestionService questionService,
        IMarketplaceQuestionSyncService syncService,
        IMarketplaceQuestionAnswerService answerService,
        IMarketplaceQuestionAiSettingService aiSettingService,
        IMarketplaceQuestionKnowledgeSourceService knowledgeService,
        IMarketplaceQuestionAiModelMappingService modelMappingService,
        IMarketplaceQuestionReportService reportService,
        ICompanyAccessService companyAccess)
    {
        _reportService = reportService;
        _companyAccess = companyAccess;
        _questionService = questionService;
        _syncService = syncService;
        _answerService = answerService;
        _aiSettingService = aiSettingService;
        _knowledgeService = knowledgeService;
        _modelMappingService = modelMappingService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    // ══════════════════════════════════════
    //  EKRAN
    // ══════════════════════════════════════

    /// <summary>
    /// Platform paneli: şirketin soru aktarılan pazaryerleri, her birinin açık (cevap bekleyen) ve toplam soru sayısı,
    /// ayrıca tüm platformların toplamı.
    /// </summary>
    [AiAction("marketplace_questions.get_platforms", AiAppActionKind.Read, "Soruların geldiği pazaryeri hesapları ve her birindeki soru sayıları.", MenuUrl = MenuUrls.MarketplaceQuestions)]
    [HttpGet("by-company/{companyId:guid}/platforms")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionPlatformSummaryResponse>>> GetPlatformsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, companyId, cancellationToken);
        var data = await _questionService.GetPlatformsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionPlatformSummaryResponse>.Success(data, data.Platforms.Count));
    }

    /// <summary>
    /// Veritabanına aktarılmış soruları sayfalı listeler. Platform <c>ProviderCode</c> ile (boşsa tüm platformlar),
    /// sekmeler <c>IsOpen</c> (Bekleyen) / <c>StatusCode</c> (ANSWERED, CLOSED …) ile, arama <c>SearchTerm</c> ile süzülür;
    /// en yeni soru başa gelir.
    /// </summary>
    [AiAction("marketplace_questions.list_questions", AiAppActionKind.Read, "Pazaryeri soruları, sayfa sayfa: metin, pazaryeri, durum, açık / acil, tarih ve ürün koduna göre süzülür.", MenuUrl = MenuUrls.MarketplaceQuestions, Guidance = "Cevap bekleyenler için isOpen: true; süresi dolmak üzere olanlar için isUrgent: true. Soruyu açıp cevap yazmak Sohbetler işleriyledir (conversations.*).")]
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketplaceQuestionListItemResponse>>>> GetPagedAsync([FromBody] MarketplaceQuestionListRequest request, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, request.CompanyId, cancellationToken);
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
        // Soru başka şirketinse gösterilmez (Sistem Yöneticisi hariç)
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, data.CompanyId, cancellationToken);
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

    /// <summary>
    /// Soru &amp; Cevap raporu (kullanıcının şirketi): aralıktaki soruların cevap süresi, cevap kaynakları, AI konuları,
    /// günlük seyir, en çok soru alan ürünler ve ret nedenleri. Tarih boşsa son 30 gün.
    /// </summary>
    [AiAction("marketplace_questions.get_report", AiAppActionKind.Read, "Bir tarih aralığında soruların cevaplanma raporu: cevap süreleri, AI / kullanıcı cevapları, konular, günlük seyir, en çok soru alan ürünler.", MenuUrl = MenuUrls.MarketplaceQuestionReports)]
    [HttpPost("report")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionReportResponse>>> GetReportAsync([FromBody] MarketplaceQuestionReportRequest request, CancellationToken cancellationToken)
    {
        var data = await _reportService.GetReportAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionReportResponse>.Success(data));
    }

    // ══════════════════════════════════════
    //  CEVAPLAMA
    // ══════════════════════════════════════

    /// <summary>
    /// AI cevap taslağı: soru, pazaryerindeki ürün bilgisi (açıklama, özellik, beden / renk stoğu), şirketin mağaza
    /// bilgileri (Soru &amp; Cevap AI ayarı) ve aynı ürüne panelden verilmiş cevaplarla üretilir. Taslak gönderilmez;
    /// sorunun son taslağı olarak kaydedilir.
    /// </summary>
    [HttpPost("ai-draft")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAiDraftResponse>>> CreateAiDraftAsync([FromBody] MarketplaceQuestionAiDraftRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerService.CreateAiDraftAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAiDraftResponse>.Success(data));
    }

    /// <summary>
    /// Cevabı sorunun pazaryerine gönderir, cevaplayan kullanıcıyla kaydeder ve güncel soru detayını döner.
    /// </summary>
    [HttpPost("answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionDetailResponse>>> SendAnswerAsync([FromBody] SendMarketplaceQuestionAnswerRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerService.SendAnswerAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionDetailResponse>.Success(data));
    }

    /// <summary>
    /// Sorunun AI Geçmişi: her AI denemesinde AI'ın gördükleri, cevabı, gerekçesi ve kararı (gönderildi / bekletildi /
    /// hata). AI'a giden tam metin ve ham cevap yalnız Sistem Yöneticisi'ne döner. Yalnız kullanıcının şirketinin sorusu.
    /// </summary>
    [AiAction("marketplace_questions.get_ai_history", AiAppActionKind.Read, "Bir sorunun AI geçmişi: hazırlanan taslaklar, sorunun konusu, otomatik cevabın neden gönderilmediği.", MenuUrl = MenuUrls.MarketplaceQuestions)]
    [HttpGet("{id:guid}/ai-history")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAiHistoryResponse>>> GetAiHistoryAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _answerService.GetAiHistoryAsync(id, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAiHistoryResponse>.Success(data));
    }

    // ══════════════════════════════════════
    //  TEST ALANI (hiçbir şey kaydedilmez / gönderilmez)
    // ══════════════════════════════════════

    /// <summary>
    /// Müşteri gibi sorulan soruyu gerçek cevaplamayla aynı akıştan geçirip AI cevabını döner; otomatik cevaplamada
    /// gönderilip gönderilmeyeceğini de söyler. AI'a giden metin ve ham cevap (Log) yalnız Sistem Yöneticisi'ne döner.
    /// </summary>
    [HttpPost("test/answer")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionTestAnswerResponse>>> TestAnswerAsync([FromBody] TestMarketplaceQuestionAnswerRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerService.TestAnswerAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionTestAnswerResponse>.Success(data));
    }

    /// <summary>
    /// Test Alanı'nda seçilecek ürünler: şirketin sorularında geçen ürünler, son soru tarihine göre (en fazla 300).
    /// </summary>
    [HttpGet("test/products")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionTestProductResponse>>>> GetTestProductsAsync(CancellationToken cancellationToken)
    {
        var data = await _answerService.GetTestProductsAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionTestProductResponse>>.Success(data, data.Count));
    }

    // ══════════════════════════════════════
    //  AI AYARI (şirket token'daki kullanıcıdan)
    // ══════════════════════════════════════

    /// <summary>Kullanıcının şirketinin Soru &amp; Cevap AI ayarı; kayıt yoksa varsayılanlar (otomatik cevaplama kapalı).</summary>
    [AiAction("marketplace_questions.get_answer_settings", AiAppActionKind.Read, "AI cevaplama ayarları: ton, uzunluk, cevabın altına eklenen yazı, pazaryerine göre otomatik cevaplama, otomatik gönderilecek konular, test modu.", MenuUrl = MenuUrls.MarketplaceQuestionSettings)]
    [HttpGet("ai-settings")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAiSettingsResponse>>> GetAiSettingsAsync(CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAiSettingsResponse>.Success(data));
    }

    /// <summary>Kullanıcının şirketinin Soru &amp; Cevap AI ayarını kaydeder (ton, uzunluk, pazaryerine göre otomatik cevaplama).</summary>
    [AiAction("marketplace_questions.save_answer_settings", AiAppActionKind.Change, "AI cevaplama ayarlarını kaydeder (ton, uzunluk, pazaryerine göre otomatik cevaplama ve konuları).", MenuUrl = MenuUrls.MarketplaceQuestionSettings, CurrentValueAction = "marketplace_questions.get_answer_settings", Guidance = "Bugünkü ayarın tamamını gönder, yalnız istenen alanı değiştir. Otomatik cevaplama açıkken seçilen konulardaki cevaplar onay beklemeden pazaryerine gönderilir ve herkese açık yayınlanır; açmadan önce bunu kullanıcıya söyle. Test modunda cevap hazırlanır ama gönderilmez.")]
    [HttpPost("ai-settings")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAiSettingsResponse>>> SaveAiSettingsAsync([FromBody] SaveMarketplaceQuestionAiSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAiSettingsResponse>.Success(data));
    }

    /// <summary>
    /// Ürün Bilgisi ayarı: AI'ın ürünü pazaryerinde bulamadığında (ya da her soruda) baktığı e-ticaret sitesi, siteye ne zaman
    /// bakılacağı ve seçilebilecek siteler (şirketin Eklentiler'de bağlı Ticimax / ikas / Shopify eklentileri).
    /// </summary>
    [AiAction("marketplace_questions.get_site_settings", AiAppActionKind.Read, "Ürün bilgisi ayarı: ürün pazaryerinde bulunamazsa ya da bilgisi eksikse AI'ın baktığı e-ticaret sitesi ve seçilebilecek siteler.", MenuUrl = MenuUrls.MarketplaceQuestionSettings)]
    [HttpGet("ai-settings/site")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionSiteSettingsResponse>>> GetSiteSettingsAsync(CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.GetSiteAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionSiteSettingsResponse>.Success(data));
    }

    /// <summary>Ürün Bilgisi ayarını kaydeder (site ve siteye ne zaman bakılacağı); öteki AI ayarları değişmez.</summary>
    [AiAction("marketplace_questions.save_site_settings", AiAppActionKind.Change, "Ürün bilgisi ayarını kaydeder: AI'ın ürünü pazaryerinde bulamadığında (missing) ya da her soruda (always) bakacağı e-ticaret sitesi; site boşsa siteye bakılmaz.", MenuUrl = MenuUrls.MarketplaceQuestionSettings, CurrentValueAction = "marketplace_questions.get_site_settings")]
    [HttpPost("ai-settings/site")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionSiteSettingsResponse>>> SaveSiteSettingsAsync([FromBody] SaveMarketplaceQuestionSiteSettingsRequest request, CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.SaveSiteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionSiteSettingsResponse>.Success(data));
    }

    /// <summary>
    /// Bir pazaryerinde test modunda hazırlanıp bekleyen AI cevaplarını pazaryerine gönderir (test modu kapatılırken,
    /// kullanıcı onayıyla). Bir çağrıda en fazla 20; kalan sayı döner, ekran bitene kadar yeniden çağırır.
    /// </summary>
    [HttpPost("ai-settings/test-drafts/send")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionTestDraftSendResult>>> SendTestDraftsAsync([FromBody] SendMarketplaceQuestionTestDraftsRequest request, CancellationToken cancellationToken)
    {
        var data = await _answerService.SendTestDraftsAsync(request, CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionTestDraftSendResult>.Success(data));
    }

    /// <summary>Seçilebilecek aktif AI sağlayıcıları ve aktif modelleri (model eşleştirme ve testte model seçimi; yalnız Sistem Yöneticisi).</summary>
    [SystemAdminRequired]
    [HttpGet("ai-settings/models")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionAiProviderOption>>>> GetAiModelOptionsAsync(CancellationToken cancellationToken)
    {
        var data = await _aiSettingService.GetModelOptionsAsync(cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionAiProviderOption>>.Success(data));
    }

    // ══════════════════════════════════════
    //  BİLGİ KAYNAKLARI (şirket token'daki kullanıcıdan)
    // ══════════════════════════════════════

    /// <summary>
    /// Ekrandaki yetki: talimat bölümleri, bilgi kaynağı tipleri, pazaryeri modelleri ve testte model seçimi yalnız Sistem
    /// Yöneticisi (API de bunu zorlar; ekran yalnız düğmeleri gizler).
    /// </summary>
    [HttpGet("access")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAccessResponse>>> GetAccessAsync(CancellationToken cancellationToken)
    {
        var data = await _knowledgeService.GetAccessAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAccessResponse>.Success(data));
    }

    /// <summary>Kullanıcının şirketinin bilgi kaynakları: önce AI talimatı bölümleri, sonra bilgiler (talimat yoksa varsayılanlar eklenir).</summary>
    [HttpGet("knowledge")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionKnowledgeSourceResponse>>>> GetKnowledgeAsync(CancellationToken cancellationToken)
    {
        var data = await _knowledgeService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionKnowledgeSourceResponse>>.Success(data));
    }

    /// <summary>Bilgi kaynağı ekler.</summary>
    [HttpPost("knowledge/create")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionKnowledgeSourceResponse>>> CreateKnowledgeAsync([FromBody] CreateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionKnowledgeSourceResponse>.Success(data));
    }

    /// <summary>Bilgi kaynağını günceller (aktif / pasif dahil).</summary>
    [HttpPost("knowledge/update")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionKnowledgeSourceResponse>>> UpdateKnowledgeAsync([FromBody] UpdateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionKnowledgeSourceResponse>.Success(data));
    }

    /// <summary>Bilgi kaynağını siler.</summary>
    [HttpPost("knowledge/delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteKnowledgeAsync([FromBody] MarketplaceQuestionKnowledgeSourceIdRequest request, CancellationToken cancellationToken)
    {
        await _knowledgeService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>
    /// Cevaplanmış soruları AI'a inceletir, mevcutlarda olmayan mağaza bilgilerini pasif öneri olarak ekler.
    /// </summary>
    [HttpPost("knowledge/generate")]
    public async Task<ActionResult<ApiResponse<GenerateMarketplaceQuestionKnowledgeResponse>>> GenerateKnowledgeAsync([FromBody] GenerateMarketplaceQuestionKnowledgeRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeService.GenerateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<GenerateMarketplaceQuestionKnowledgeResponse>.Success(data));
    }

    // ══════════════════════════════════════
    //  PAZARYERİ BAŞINA AI MODELİ (tüm şirketler için ortak; yalnız Sistem Yöneticisi)
    // ══════════════════════════════════════

    /// <summary>Soru aktarımı desteklenen pazaryerleri ve eşleştirilen AI modelleri.</summary>
    [SystemAdminRequired]
    [HttpGet("ai-models")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionAiModelMappingResponse>>>> GetAiModelMappingsAsync(CancellationToken cancellationToken)
    {
        var data = await _modelMappingService.GetAllAsync(cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionAiModelMappingResponse>>.Success(data, data.Count));
    }

    /// <summary>Pazaryerinin AI modelini kaydeder; sağlayıcı boşsa eşleştirmeyi kaldırır (o pazaryerinde AI kullanılamaz).</summary>
    [SystemAdminRequired]
    [HttpPost("ai-models/save")]
    public async Task<ActionResult<ApiResponse<MarketplaceQuestionAiModelMappingResponse>>> SaveAiModelMappingAsync([FromBody] SaveMarketplaceQuestionAiModelMappingRequest request, CancellationToken cancellationToken)
    {
        var data = await _modelMappingService.SaveAsync(request, cancellationToken);
        return Ok(ApiResponse<MarketplaceQuestionAiModelMappingResponse>.Success(data));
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
        // Sistem Yöneticisi dışındakiler yalnız kendi şirketinin bağlantılarını görür
        var scope = await _companyAccess.ResolveCompanyScopeAsync(CurrentUserId, companyId, cancellationToken);
        var data = await _syncService.GetProvidersAsync(scope, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionProviderResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Şirketin (isteğe bağlı tek pazaryerinin) sorularını sağlayıcıdan çekip kendi tablolarımıza yazar. Tarih verilmezse
    /// kaldığı yerden devam eder; verilirse o aralık (en fazla 7 gün, EndDate boşsa şimdiye kadar) taranır ve kaldığı yer değişmez.
    /// </summary>
    [AiAction("marketplace_questions.sync", AiAppActionKind.Change, "Pazaryerlerinden yeni soruları hemen çeker (isteğe bağlı tek pazaryeri ya da en çok 7 günlük tarih aralığı).", MenuUrl = MenuUrls.MarketplaceQuestions, Guidance = "Otomatik cevaplama açıksa çekilen sorular cevaplanıp pazaryerine gönderilebilir.")]
    [HttpPost("sync")]
    public async Task<ActionResult<ApiResponse<List<MarketplaceQuestionSyncResult>>>> SyncAsync([FromBody] MarketplaceQuestionSyncRequest request, CancellationToken cancellationToken)
    {
        await _companyAccess.EnsureCanAccessCompanyAsync(CurrentUserId, request.CompanyId, cancellationToken);
        var data = await _syncService.SyncCompanyAsync(request, cancellationToken);
        return Ok(ApiResponse<List<MarketplaceQuestionSyncResult>>.Success(data, data.Count));
    }

    /// <summary>
    /// Şirket + pazaryeri bazında senkron durumlarını sayfalı listeler (CompanyId boşsa tüm şirketler); yalnız Sistem Yöneticisi.
    /// </summary>
    [SystemAdminRequired]
    [HttpPost("sync-states/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MarketplaceQuestionSyncStateResponse>>>> GetSyncStatesPagedAsync([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _syncService.GetSyncStatesPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<MarketplaceQuestionSyncStateResponse>>.Success(data, data.TotalCount));
    }

    /// <summary>
    /// Şirket + pazaryeri senkronunu açar/kapatır ve çalışma aralığını değiştirir; yalnız Sistem Yöneticisi.
    /// </summary>
    [SystemAdminRequired]
    [HttpPut("sync-states/{companyExtensionId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateSyncStateAsync(Guid companyExtensionId, [FromBody] UpdateMarketplaceQuestionSyncStateRequest request, CancellationToken cancellationToken)
    {
        await _syncService.UpdateSyncStateAsync(companyExtensionId, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Senkron durumu güncellendi."));
    }
}
