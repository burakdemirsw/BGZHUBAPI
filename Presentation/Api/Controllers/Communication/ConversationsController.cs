using Application.DTOs.Customer;
using Ai.Application.DTOs.Chat;
using Api.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Api.Controllers;

[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("AI_CHAT")]
[ApiController]
[Route("api/[controller]")]
public class ConversationsController : ControllerBase
{
    private readonly IConversationService _conversationService;
    private readonly IConversationOrganizerService _organizerService;
    private readonly IAiChatService _aiChatService;
    private readonly IAiChatAttachmentService _attachmentService;
    private readonly IAiChatRunTracker _runTracker;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public ConversationsController(
        IConversationService conversationService,
        IConversationOrganizerService organizerService,
        IAiChatService aiChatService,
        IAiChatAttachmentService attachmentService,
        IAiChatRunTracker runTracker,
        IHostApplicationLifetime applicationLifetime)
    {
        _conversationService = conversationService;
        _organizerService = organizerService;
        _aiChatService = aiChatService;
        _attachmentService = attachmentService;
        _runTracker = runTracker;
        _applicationLifetime = applicationLifetime;
    }
    /// <summary>
    /// Yeni bir konuşma oluşturur ve oluşturulan konuşmanın tam detayını döner.
    /// </summary>
    [HttpPost("create-conversation")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> CreateConversationAsync([FromBody] CreateTestConversationRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var companyId = await _conversationService.GetUserCompanyIdAsync(userId);
        var conversationId = await _conversationService.CreateConversationAsync(companyId, userId, request.FirstName, request.LastName);
        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Created(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CHAT UI ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Kullanıcının sohbet listesini getirir.
    /// </summary>
    [HttpGet("list")]
    public async Task<ActionResult<ApiResponse<ConversationListResponse>>> GetConversationListAsync([FromQuery] GetConversationsRequest request, CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetUserConversationsAsync(userId, request);
        return Ok(ApiResponse<ConversationListResponse>.Success(data));
    }

    /// <summary>
    /// Conversation'a ait mesajları getirir.
    /// </summary>
    [HttpGet("{conversationId:guid}/messages")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> GetConversationMessagesAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Success(data));
    }

    /// <summary>
    /// Conversation içine kullanıcı mesajını kaydeder, AI yanıtını üretir ve güncel konuşma detayını döner.
    /// İstemci bağlantıyı kapatsa da (uygulama kapandı, telefon uyudu) cevap üretilip kaydedilir; görülmeyen cevabın
    /// bildirimi gider.
    /// </summary>
    [HttpPost("{conversationId:guid}/reply")]
    public async Task<ActionResult<ApiResponse<ConversationReplyResponse>>> ReplyAsync(
        Guid conversationId,
        [FromBody] ConversationReplyRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateReplyRequest(request);
        if (validationError is not null)
            return BadRequest(ApiResponse<ConversationReplyResponse>.Fail(validationError, 400));

        var userId = GetUserIdFromClaims();
        var companyId = await _conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);
        await _attachmentService.EnsurePendingAsync(userId, request.AttachmentIds ?? [], cancellationToken);
        // Cevapta isteğin iptali bilerek kullanılmaz: kullanıcı uygulamadan çıkınca cevap yarıda kalmamalı
        var aiResponse = await _aiChatService.SendMessageAsync(
            BuildAiChatRequest(conversationId, companyId, request, userId), _applicationLifetime.ApplicationStopping);

        if (!aiResponse.Success)
        {
            var message = string.IsNullOrWhiteSpace(aiResponse.Error)
                ? "AI yanıtı üretilemedi."
                : aiResponse.Error;

            return BadRequest(ApiResponse<ConversationReplyResponse>.Fail(message, 400));
        }

        var conversation = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        var stats = await _conversationService.GetConversationStatsAsync(conversationId);
        // Maliyet sohbetin cevabıyla dönmez: yalnız Sistem Yöneticisi, AiRequestLogs/reports/record'dan okur.
        var data = new ConversationReplyResponse(conversation, aiResponse with { CostUsd = null }, stats with { TotalCostUsd = null });
        return Ok(ApiResponse<ConversationReplyResponse>.Success(data));
    }

    /// <summary>
    /// Hazırlanan cevabı durdurur; yalnız soruyu soran durdurabilir. Durdurulan cevap sohbete "Cevap durduruldu." olarak yazılır.
    /// Cevap bittiyse ya da henüz sıradaysa <c>isStopped</c> false döner.
    /// </summary>
    [HttpPost("{conversationId:guid}/stop")]
    public async Task<ActionResult<ApiResponse<ConversationStopResponse>>> StopAsync(Guid conversationId)
    {
        var userId = GetUserIdFromClaims();
        await _conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationStopResponse>.Success(new ConversationStopResponse(_runTracker.TryStop(conversationId, userId))));
    }

    /// <summary>
    /// Cevap kullanıcının ekranında göründü; mesaj okundu işaretlenir ve "Cevabınız hazır" bildirimi gönderilmez.
    /// </summary>
    [HttpPost("{conversationId:guid}/messages/{messageId:guid}/seen")]
    public async Task<ActionResult<ApiResponse<object>>> MarkMessageSeenAsync(Guid conversationId, Guid messageId)
    {
        await _conversationService.MarkMessageSeenAsync(GetUserIdFromClaims(), conversationId, messageId);
        return Ok(ApiResponse<object>.NoContent("Mesaj görüldü olarak işaretlendi."));
    }

    /// <summary>
    /// Mesaja like/dislike reaction uygular.
    /// </summary>
    [HttpPost("{conversationId:guid}/messages/{messageId:guid}/reaction")]
    public async Task<ActionResult<ApiResponse<object>>> SetMessageReactionAsync(
        Guid conversationId,
        Guid messageId,
        [FromBody] ConversationMessageReactionRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        await _conversationService.SetMessageReactionAsync(userId, conversationId, messageId, request.IsLiked, request.Reason, request.Description);

        return Ok(ApiResponse<object>.NoContent("Mesaj reaction güncellendi."));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // SOHBET İŞLEMLERİ (arşiv, ad, sabitleme, bölüm)
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Konuşmayı arşivler: firmadaki herkesin listesinden çıkar, arşivlenenler listesinde durur (list, Type = ArchivedMessages).
    /// Yeniden soru sorulunca kendiliğinden listeye döner.
    /// </summary>
    [HttpPost("{id:guid}/archive")]
    public async Task<ActionResult<ApiResponse<object>>> ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.ArchiveAsync(GetUserIdFromClaims(), id);
        return Ok(ApiResponse<object>.NoContent("Konuşma arşivlendi."));
    }

    /// <summary>
    /// Konuşmayı arşivden çıkarır.
    /// </summary>
    [HttpPost("{id:guid}/unarchive")]
    public async Task<ActionResult<ApiResponse<object>>> UnarchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.UnarchiveAsync(GetUserIdFromClaims(), id);
        return Ok(ApiResponse<object>.NoContent("Konuşma arşivden çıkarıldı."));
    }

    /// <summary>
    /// Konuşmanın adını değiştirir (firmadaki herkeste); boş ad otomatik ada döndürür.
    /// </summary>
    [HttpPost("{id:guid}/rename")]
    public async Task<ActionResult<ApiResponse<object>>> RenameAsync(Guid id, [FromBody] RenameConversationRequest request, CancellationToken cancellationToken)
    {
        await _conversationService.RenameAsync(GetUserIdFromClaims(), id, request.Title);
        return Ok(ApiResponse<object>.NoContent("Konuşmanın adı değiştirildi."));
    }

    /// <summary>
    /// Konuşmayı kullanıcının kendi listesinde üste sabitler.
    /// </summary>
    [HttpPost("{id:guid}/pin")]
    public async Task<ActionResult<ApiResponse<object>>> PinAsync(Guid id, CancellationToken cancellationToken)
    {
        await _organizerService.SetPinnedAsync(GetUserIdFromClaims(), id, isPinned: true, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Konuşma sabitlendi."));
    }

    /// <summary>
    /// Konuşmanın sabitlemesini kaldırır.
    /// </summary>
    [HttpPost("{id:guid}/unpin")]
    public async Task<ActionResult<ApiResponse<object>>> UnpinAsync(Guid id, CancellationToken cancellationToken)
    {
        await _organizerService.SetPinnedAsync(GetUserIdFromClaims(), id, isPinned: false, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Konuşmanın sabitlemesi kaldırıldı."));
    }

    /// <summary>
    /// Konuşmayı kullanıcının kendi bölümüne taşır; bölüm boşsa bölümden çıkarır.
    /// </summary>
    [HttpPost("{id:guid}/section")]
    public async Task<ActionResult<ApiResponse<object>>> MoveToSectionAsync(Guid id, [FromBody] MoveConversationRequest request, CancellationToken cancellationToken)
    {
        await _organizerService.MoveToSectionAsync(GetUserIdFromClaims(), id, request.SectionId, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Konuşma taşındı."));
    }



    // ══════════════════════════════════════════════════════════════════════════════
    // PRİVATE HELPER METHODS
    // ══════════════════════════════════════════════════════════════════════════════

    private Guid GetUserIdFromClaims()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? User.FindFirst("sub")?.Value
            ?? User.FindFirst("userId")?.Value;

        if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
        {
            throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");
        }

        return userId;
    }

    private static string? ValidateReplyRequest(ConversationReplyRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return "Message zorunludur.";

        // Model AI Sohbet'in AI Ayarları'ndan gelir (uygulama + şirket bazında); istekte asistan / model seçilmez.
        return null;
    }

    // Şirket istekten alınmaz: token'daki kullanıcının şirketi ve konuşma bu şirkete ait (GetAccessibleConversationCompanyIdAsync)
    private static AiChatRequest BuildAiChatRequest(Guid conversationId, Guid companyId, ConversationReplyRequest request, Guid userId)
    {
        return new AiChatRequest(
            ConversationId: conversationId,
            CompanyId: companyId,
            Message: request.Message,
            UserId: userId,
            Effort: request.Effort,
            AttachmentIds: request.AttachmentIds,
            IsVoice: request.IsVoice);
    }
}

/// <param name="Effort">Düşünme düzeyi (low, medium, high, xhigh, max); boşsa şirketin AI Ayarları'ndaki geçerlidir.</param>
/// <param name="AttachmentIds">Soruya eklenen dosyalar (AiChatAttachments/upload ile yüklenmiş).</param>
/// <param name="IsVoice">Soru sesli sohbetten geldi; cevap kısa ve konuşur gibi başlar, sesli okunur.</param>
public record ConversationReplyRequest(
    string Message,
    string? Effort = null,
    List<Guid>? AttachmentIds = null,
    bool IsVoice = false);

/// <param name="IsStopped">Cevap durduruldu.</param>
public record ConversationStopResponse(bool IsStopped);

public record ConversationMessageReactionRequest(
    bool? IsLiked,
    string? Reason = null,
    string? Description = null);
