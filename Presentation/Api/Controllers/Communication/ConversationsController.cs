using Application.DTOs.Customer;
using Ai.Application.DTOs.Chat;
using Application.DTOs.Common;
using Api.Common;
using Api.Common.Models;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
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
    private readonly IAiChatSourceService _sourceService;
    private readonly IAiChatService _aiChatService;
    private readonly IAiChatAttachmentService _attachmentService;
    private readonly IAiChatRunTracker _runTracker;
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly IHostApplicationLifetime _applicationLifetime;

    public ConversationsController(
        IConversationService conversationService,
        IConversationOrganizerService organizerService,
        IAiChatSourceService sourceService,
        IAiChatService aiChatService,
        IAiChatAttachmentService attachmentService,
        IAiChatRunTracker runTracker,
        IWebHostEnvironment webHostEnvironment,
        IHostApplicationLifetime applicationLifetime)
    {
        _conversationService = conversationService;
        _organizerService = organizerService;
        _sourceService = sourceService;
        _aiChatService = aiChatService;
        _attachmentService = attachmentService;
        _runTracker = runTracker;
        _webHostEnvironment = webHostEnvironment;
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

    /// <summary>
    /// Müşteri kaydının (ör. Sohbetler ekranındaki site sohbeti) AI sohbetini mesajlarıyla getirir. Bu müşteride henüz soru
    /// sorulmadıysa data boştur; sohbet ilk soruda <c>source/open</c> ile açılır.
    /// </summary>
    [HttpPost("source/find")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse?>>> FindSourceConversationAsync(
        [FromBody] AiChatSourceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var companyId = await _conversationService.GetUserCompanyIdAsync(userId);
        var conversationId = await _sourceService.FindConversationIdAsync(userId, companyId, request, cancellationToken);
        var data = conversationId is { } id ? await _conversationService.GetConversationMessagesAsync(userId, id) : null;
        return Ok(ApiResponse<ConversationMessagesResponse?>.Success(data));
    }

    /// <summary>
    /// Müşteri kaydının AI sohbetini açar; varsa onu döner. Kayıt başına tek sohbet vardır, AI Sohbet'in listesinde de görünür
    /// ve yalnız okur.
    /// </summary>
    [HttpPost("source/open")]
    public async Task<ActionResult<ApiResponse<ConversationMessagesResponse>>> OpenSourceConversationAsync(
        [FromBody] AiChatSourceRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var companyId = await _conversationService.GetUserCompanyIdAsync(userId);
        var conversationId = await _sourceService.OpenConversationAsync(userId, companyId, request, cancellationToken);
        var data = await _conversationService.GetConversationMessagesAsync(userId, conversationId);
        return Ok(ApiResponse<ConversationMessagesResponse>.Success(data));
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CHAT UI ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Sidebar için conversation tiplerinin sayılarını getirir.
    /// (Gelen Mesajlar, Arşivlenenler, Kilitlenenler)
    /// </summary>
    [HttpGet("sidebar")]
    public async Task<ActionResult<ApiResponse<ConversationSidebarResponse>>> GetSidebarAsync(CancellationToken cancellationToken)
    {
        var userId = GetUserIdFromClaims();
        var data = await _conversationService.GetSidebarCountsAsync(userId);
        return Ok(ApiResponse<ConversationSidebarResponse>.Success(data));
    }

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
    /// Yanıt beklemek istemeyen istemciler için reply-async kullanılmalıdır.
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
    /// Kullanıcı mesajını kaydeder ve AI işlemesini arka plan kuyruğuna bırakır (202 Accepted).
    /// AI yanıtı hazır olduğunda SignalR "NewMessage" olayı ile konuşma grubuna iletilir;
    /// istemci PresenceHub.JoinConversation ile gruba katılmış olmalıdır.
    /// </summary>
    [HttpPost("{conversationId:guid}/reply-async")]
    public async Task<ActionResult<ApiResponse<AiChatEnqueueResponse>>> ReplyAsyncQueuedAsync(
        Guid conversationId,
        [FromBody] ConversationReplyRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateReplyRequest(request);
        if (validationError is not null)
            return BadRequest(ApiResponse<AiChatEnqueueResponse>.Fail(validationError, 400));

        var userId = GetUserIdFromClaims();
        var companyId = await _conversationService.GetAccessibleConversationCompanyIdAsync(userId, conversationId);
        await _attachmentService.EnsurePendingAsync(userId, request.AttachmentIds ?? [], cancellationToken);
        var data = await _aiChatService.EnqueueMessageAsync(BuildAiChatRequest(conversationId, companyId, request, userId), cancellationToken);

        return Accepted(ApiResponse<AiChatEnqueueResponse>.Success(data));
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

    /// <summary>
    /// Mesaja ait like/dislike gerekçelerini getirir.
    /// </summary>
    [HttpGet("{conversationId:guid}/messages/{messageId:guid}/reaction-reasons")]
    public async Task<ActionResult<ApiResponse<List<MessageReactionReasonResponse>>>> GetMessageReactionReasonsAsync(
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken)
    {
        var data = await _conversationService.GetMessageReactionReasonsAsync(conversationId, messageId);
        return Ok(ApiResponse<List<MessageReactionReasonResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmadaki tüm mesajlara ait like/dislike gerekçelerini getirir.
    /// </summary>
    [HttpGet("{conversationId:guid}/reaction-reasons")]
    public async Task<ActionResult<ApiResponse<List<MessageReactionReasonResponse>>>> GetConversationReactionReasonsAsync(
        Guid conversationId,
        CancellationToken cancellationToken)
    {
        var data = await _conversationService.GetConversationReactionReasonsAsync(conversationId);
        return Ok(ApiResponse<List<MessageReactionReasonResponse>>.Success(data));
    }

    /// <summary>
    /// Like/dislike gerekçesini siler.
    /// </summary>
    [HttpPost("reaction-reasons/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteMessageReactionReasonAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.DeleteMessageReactionReasonAsync(id);
        return Ok(ApiResponse<object>.NoContent("Geri bildirim gerekçesi silindi."));
    }

    /// <summary>
    /// Konuşmaya ait excel export dosyasını indirir.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("{conversationId:guid}/exports/download")]
    public ActionResult DownloadExport(Guid conversationId, [FromQuery] Guid companyId, [FromQuery] string fileName, CancellationToken cancellationToken)
    {
        if (companyId == Guid.Empty)
            return BadRequest(ApiResponse<object>.Fail("CompanyId zorunludur.", 400));

        if (string.IsNullOrWhiteSpace(fileName))
            return BadRequest(ApiResponse<object>.Fail("fileName zorunludur.", 400));

        var safeFileName = Path.GetFileName(fileName);
        var webRoot = _webHostEnvironment.WebRootPath ?? Path.Combine(_webHostEnvironment.ContentRootPath, "wwwroot");
        var filePath = Path.Combine(webRoot, "public", "exports", companyId.ToString("N"), conversationId.ToString("N"), safeFileName);

        if (!System.IO.File.Exists(filePath))
            return NotFound(ApiResponse<object>.Fail("Excel dosyası bulunamadı.", 404));

        var contentTypeProvider = new FileExtensionContentTypeProvider();
        if (!contentTypeProvider.TryGetContentType(safeFileName, out var contentType))
            contentType = "application/octet-stream";

        return PhysicalFile(filePath, contentType, safeFileName);
    }

    // ══════════════════════════════════════════════════════════════════════════════
    // CRUD ENDPOİNTLERİ
    // ══════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Konuşmaları sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<ConversationResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _conversationService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre konuşma getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<ConversationResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _conversationService.GetByIdAsync(id);
        return Ok(ApiResponse<ConversationResponse>.Success(data));
    }

    /// <summary>
    /// Şirkete ait konuşmaları getirir.
    /// </summary>
    [HttpGet("by-company/{companyId:guid}")]
    public async Task<ActionResult<ApiResponse<List<ConversationResponse>>>> GetByCompanyIdAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var data = await _conversationService.GetByCompanyIdAsync(companyId);
        return Ok(ApiResponse<List<ConversationResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni konuşma oluşturur.
    /// </summary>
    [HttpPost]
    public async Task<ActionResult<ApiResponse<ConversationResponse>>> CreateAsync([FromBody] CreateConversationRequest request, CancellationToken cancellationToken)
    {
        var data = await _conversationService.CreateAsync(request);
        var response = ApiResponse<ConversationResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Konuşmayı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateConversationRequest request, CancellationToken cancellationToken)
    {
        await _conversationService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla güncellendi."));
    }

    /// <summary>
    /// Konuşmayı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma başarıyla silindi."));
    }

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

    /// <summary>
    /// Konuşmayı engeller.
    /// </summary>
    [HttpPost("{id:guid}/block")]
    public async Task<ActionResult<ApiResponse<object>>> BlockAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.BlockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma engellendi."));
    }

    /// <summary>
    /// Konuşma engelini kaldırır.
    /// </summary>
    [HttpPost("{id:guid}/unblock")]
    public async Task<ActionResult<ApiResponse<object>>> UnblockAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.UnblockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma engeli kaldırıldı."));
    }

    /// <summary>
    /// Konuşmayı favorilere ekler.
    /// </summary>
    [HttpPost("{id:guid}/favorite")]
    public async Task<ActionResult<ApiResponse<object>>> FavoriteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.FavoriteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma favorilere eklendi."));
    }

    /// <summary>
    /// Konuşmayı favorilerden çıkarır.
    /// </summary>
    [HttpPost("{id:guid}/unfavorite")]
    public async Task<ActionResult<ApiResponse<object>>> UnfavoriteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.UnfavoriteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma favorilerden çıkarıldı."));
    }

    /// <summary>
    /// Konuşmayı kilitler.
    /// </summary>
    [HttpPost("{id:guid}/lock")]
    public async Task<ActionResult<ApiResponse<object>>> LockAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.LockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma kilitlendi."));
    }

    /// <summary>
    /// Konuşma kilidini kaldırır.
    /// </summary>
    [HttpPost("{id:guid}/unlock")]
    public async Task<ActionResult<ApiResponse<object>>> UnlockAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.UnlockAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma kilidi kaldırıldı."));
    }

    /// <summary>
    /// Konuşmayı satış temsilcisine aktarır.
    /// </summary>
    [HttpPost("{id:guid}/escalate")]
    public async Task<ActionResult<ApiResponse<object>>> EscalateToHumanAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.EscalateToHumanAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma satış temsilcisine aktarıldı."));
    }

    /// <summary>
    /// Konuşmayı satış temsilcisinden geri alır (AI'a devreder).
    /// </summary>
    [HttpPost("{id:guid}/unescalate")]
    public async Task<ActionResult<ApiResponse<object>>> UnescalateToHumanAsync(Guid id, CancellationToken cancellationToken)
    {
        await _conversationService.UnescalateToHumanAsync(id);
        return Ok(ApiResponse<object>.NoContent("Konuşma AI'a geri devredildi."));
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
            File: request.File,
            FileType: request.FileType,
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
    string? File = null,
    string? FileType = null,
    string? Effort = null,
    List<Guid>? AttachmentIds = null,
    bool IsVoice = false);

/// <param name="IsStopped">Cevap durduruldu.</param>
public record ConversationStopResponse(bool IsStopped);

public record ConversationMessageReactionRequest(
    bool? IsLiked,
    string? Reason = null,
    string? Description = null);
