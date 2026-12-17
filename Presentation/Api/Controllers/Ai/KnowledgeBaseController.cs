using Api.Common;
using System.Security.Claims;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

/// <summary>
/// Ortak bilgi bankası: AI uygulamalarının (AI Sohbet …) bilgi ve talimatları. Uygulama istek gövdesinde gelir; şirket istekten
/// alınmaz, token'daki kullanıcının şirketidir. Genel kayıtları ve talimatları yalnız Sistem Yöneticisi değiştirir
/// (yetki serviste).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Bilgi Bankası")]
[Route("api/[controller]")]
public class KnowledgeBaseController : ControllerBase
{
    private readonly IKnowledgeBaseService _knowledgeBaseService;
    private readonly IKnowledgeBaseDraftService _draftService;

    public KnowledgeBaseController(IKnowledgeBaseService knowledgeBaseService, IKnowledgeBaseDraftService draftService)
    {
        _knowledgeBaseService = knowledgeBaseService;
        _draftService = draftService;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Uygulamanın seçilebilecek tipleri, koşulları, eklentileri ve kullanıcının Sistem Yöneticisi olup olmadığı.</summary>
    [AiAction("knowledge_base.get_options", AiAppActionKind.Read, "Bilgi Bankası’nda seçilebilecek kayıt tipleri, koşullar ve eklentiler.", Guidance = "appCode: AI_CHAT (AI Sohbet), MARKETPLACE_QUESTIONS (Soru & Cevap Merkezi) ya da STOREFRONT_ASSISTANT (Web Sitesi AI Asistanı).")]
    [HttpPost("meta")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseMetaResponse>>> GetMetaAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetMetaAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseMetaResponse>.Success(data));
    }

    /// <summary>Uygulamanın genel kayıtları ve kullanıcının şirketinin kayıtları.</summary>
    [AiAction("knowledge_base.list", AiAppActionKind.Read, "Bir uygulamanın Bilgi Bankası kayıtları: AI’nın cevap verirken kullandığı bilgi, talimat ve politikalar.", Guidance = "appCode: AI_CHAT, MARKETPLACE_QUESTIONS ya da STOREFRONT_ASSISTANT.")]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<KnowledgeBaseEntryResponse>>>> GetEntriesAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetEntriesAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<KnowledgeBaseEntryResponse>>.Success(data));
    }

    /// <summary>AI'a verilen kayıtların toplam uzunluğu ve sınırı; sınırı olmayan uygulamada veri boş döner.</summary>
    [HttpPost("capacity")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseCapacityResponse?>>> GetCapacityAsync([FromBody] KnowledgeBaseAppRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.GetCapacityAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseCapacityResponse?>.Success(data));
    }

    /// <summary>Kayıt ekler; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [AiAction("knowledge_base.create", AiAppActionKind.Change, "Bilgi Bankası’na kayıt ekler; AI sonraki cevaplarda kullanır.", Guidance = "appCode: AI_CHAT, MARKETPLACE_QUESTIONS ya da STOREFRONT_ASSISTANT. Tip, koşul ve eklenti knowledge_base.get_options sonucundan seçilir. isGeneral (bütün şirketlerde geçen kayıt) yalnız Sistem Yöneticisi’ne açıktır; şirketin kaydı için false gönder.")]
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseEntryResponse>>> CreateAsync([FromBody] CreateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.CreateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseEntryResponse>.Success(data));
    }

    /// <summary>
    /// "AI ile Yaz": kaydın metnini başlığından uygulamanın AI modeline yazdırır, hiçbir şey kaydetmez. Yalnız kullanıcının
    /// ekleyebildiği tipte yazılır; kredi uygulamanın lisansıyla düşer.
    /// </summary>
    [HttpPost("draft")]
    public async Task<ActionResult<ApiResponse<DraftKnowledgeBaseEntryResponse>>> DraftAsync([FromBody] DraftKnowledgeBaseEntryRequest request, CancellationToken cancellationToken)
    {
        var data = await _draftService.DraftAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<DraftKnowledgeBaseEntryResponse>.Success(data));
    }

    /// <summary>Kaydı günceller; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [AiAction("knowledge_base.update", AiAppActionKind.Change, "Bilgi Bankası kaydını değiştirir.", CurrentValueAction = "knowledge_base.list", Guidance = "Bugünkü kaydın bütün alanlarını gönder, yalnız istenen alanı değiştir. Genel kayıtları yalnız Sistem Yöneticisi değiştirir.")]
    [HttpPost("update")]
    public async Task<ActionResult<ApiResponse<KnowledgeBaseEntryResponse>>> UpdateAsync([FromBody] UpdateKnowledgeBaseEntryRequest request, CancellationToken cancellationToken)
    {
        var data = await _knowledgeBaseService.UpdateAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<KnowledgeBaseEntryResponse>.Success(data));
    }

    /// <summary>Kaydı siler; genel kayıt ve talimat yalnız Sistem Yöneticisi.</summary>
    [HttpPost("delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync([FromBody] KnowledgeBaseEntryIdRequest request, CancellationToken cancellationToken)
    {
        await _knowledgeBaseService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
