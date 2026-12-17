using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Web Sitesi AI Asistanı sohbetleri (Sohbetler ekranı). Şirket istekte gelmez, oturumdaki kullanıcıdan okunur;
/// başka şirketin sohbeti bulunamadı sayılır. Canlı güncelleme /hubs/storefront-chat (StorefrontChatHub) üzerindendir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[AiActionApp("Web Sitesi AI Asistanı")]
[Route("api/[controller]")]
public class StorefrontConversationsController(
    IStorefrontConversationService conversationService,
    IStorefrontChatLabelService labelService,
    IStorefrontKnowledgeSuggestionService knowledgeSuggestionService) : ControllerBase
{
    /// <summary>Dosya isteğinin sınırı; dosyanın kendi sınırı (StorefrontChatOptions.MaxAttachmentBytes) servistedir.</summary>
    private const long MaxFileRequestBytes = 30 * 1024 * 1024;

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Sohbet listesi (son mesaja göre) ve sekme sayıları: tümü, çevrimiçi, cevap bekleyen, okunmamış, siparişli.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationListResponse>>> GetListAsync(
        [FromBody] StorefrontConversationListRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.GetListAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationListResponse>.Success(data));
    }

    /// <summary>Sohbetin mesajları, müşterisi, açık sepeti ve siparişleri.</summary>
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationDetailResponse>>> GetDetailAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.GetDetailAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationDetailResponse>.Success(data));
    }

    /// <summary>Okunmamış ziyaretçi mesajlarını okundu sayar.</summary>
    [HttpPost("read")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> MarkReadAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.MarkReadAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Temsilci mesajı: ziyaretçi sitedeki sohbet penceresinde görür; sohbette AI açıksa durdurulur.</summary>
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<SendStorefrontConversationMessageResponse>>> SendMessageAsync(
        [FromBody] SendStorefrontConversationMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SendMessageAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SendStorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>
    /// Temsilcinin dosyası (multipart: id, file; isteğe bağlı text, replyToMessageId, clientMessageId). Fotoğraf, video, PDF
    /// ve ofis belgeleri kabul edilir.
    /// </summary>
    [HttpPost("send-file")]
    [RequestSizeLimit(MaxFileRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileRequestBytes)]
    public async Task<ActionResult<ApiResponse<SendStorefrontConversationMessageResponse>>> SendFileAsync(
        [FromForm] Guid id,
        IFormFile file,
        [FromForm] string? text,
        [FromForm] Guid? replyToMessageId,
        [FromForm] Guid? clientMessageId,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var data = await conversationService.SendFileAsync(
            CurrentUserId,
            new SendStorefrontConversationMessageRequest(id, text, replyToMessageId, clientMessageId),
            new StorefrontAttachmentFile(file.FileName, file.Length, stream),
            cancellationToken);
        return Ok(ApiResponse<SendStorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Temsilci yazıyor: ziyaretçinin sohbet penceresinde birkaç saniye görünür, kaydedilmez.</summary>
    [HttpPost("typing")]
    public async Task<ActionResult<ApiResponse<bool>>> NotifyTypingAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        await conversationService.NotifyTypingAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>Mesajı siler: panelden ve ziyaretçinin sohbet penceresinden kalkar, geri alınamaz.</summary>
    [HttpPost("delete-message")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> DeleteMessageAsync(
        [FromBody] DeleteStorefrontConversationMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.DeleteMessageAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbette AI'yı durdurur (isAiPaused: true) ya da yeniden açar ("AI'ya devret").</summary>
    [HttpPost("ai")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetAiPausedAsync(
        [FromBody] SetStorefrontConversationAiRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetAiPausedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbetin atanabileceği kullanıcılar (şirketin aktif kullanıcıları).</summary>
    [HttpGet("assignees")]
    public async Task<ActionResult<ApiResponse<List<StorefrontAssigneeResponse>>>> GetAssigneesAsync(CancellationToken cancellationToken)
    {
        var data = await conversationService.GetAssigneesAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<StorefrontAssigneeResponse>>.Success(data));
    }

    /// <summary>Sohbeti kullanıcıya atar; assigneeId null ise atamayı kaldırır.</summary>
    [HttpPost("assign")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> AssignAsync(
        [FromBody] AssignStorefrontConversationRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.AssignAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Seçilen sohbetlerden AI ile Bilgi Bankası önerisi çıkarır; hiçbir şey kaydetmez.</summary>
    [HttpPost("suggest-knowledge")]
    public async Task<ActionResult<ApiResponse<SuggestStorefrontKnowledgeResponse>>> SuggestKnowledgeAsync(
        [FromBody] SuggestStorefrontKnowledgeRequest request,
        CancellationToken cancellationToken)
    {
        var data = await knowledgeSuggestionService.SuggestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SuggestStorefrontKnowledgeResponse>.Success(data));
    }

    /// <summary>Sohbeti arşive kaldırır (isArchived: true) ya da arşivden çıkarır.</summary>
    [HttpPost("archive")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetArchivedAsync(
        [FromBody] SetStorefrontConversationArchivedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetArchivedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbeti okunmadı işaretler; sohbet yeniden açılınca kalkar.</summary>
    [HttpPost("unread")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> MarkUnreadAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.MarkUnreadAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbeti listenin başına sabitler (isPinned: true) ya da sabitlemeyi kaldırır.</summary>
    [HttpPost("pin")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetPinnedAsync(
        [FromBody] SetStorefrontConversationPinnedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetPinnedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbeti sessize alır (isMuted: true) ya da açar: sessizde yeni mesaj bildirimi gitmez.</summary>
    [AiAction("storefront.set_muted", AiAppActionKind.Change, "Site sohbetini sessize alır ya da açar; sessizdeyken yeni mesaj bildirimi gelmez.", MenuUrl = MenuUrls.StorefrontConversations, Guidance = "id, Sohbetler’deki (conversations.list) site sohbetinin kimliğidir.")]
    [HttpPost("mute")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetMutedAsync(
        [FromBody] SetStorefrontConversationMutedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetMutedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Ziyaretçinin "yetkiliye bildir" isteğini sohbete yazmadan kapatır (ilgilenildi).</summary>
    [AiAction("storefront.resolve_operator_request", AiAppActionKind.Change, "Ziyaretçinin yetkiliye bildir isteğini ilgilenildi olarak kapatır; sohbete bir şey yazılmaz.", MenuUrl = MenuUrls.StorefrontConversations, Guidance = "id, Sohbetler’deki (conversations.list) site sohbetinin kimliğidir.")]
    [HttpPost("resolve-operator-request")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> ResolveOperatorRequestAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.ResolveOperatorRequestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Ziyaretçiyi engeller (isBlocked: true) ya da engeli kaldırır; aynı telefonla açılan sohbetlere de uygulanır.</summary>
    [AiAction("storefront.set_blocked", AiAppActionKind.Change, "Site ziyaretçisini engeller ya da engeli kaldırır; aynı telefonla açılan sohbetlere de uygulanır.", MenuUrl = MenuUrls.StorefrontConversations, Guidance = "id, Sohbetler’deki (conversations.list) site sohbetinin kimliğidir. Engellenen ziyaretçi asistanla yazışamaz; engellemeden önce kullanıcıya söyle.")]
    [HttpPost("block")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationStateResponse>>> SetBlockedAsync(
        [FromBody] SetStorefrontConversationBlockedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetBlockedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationStateResponse>.Success(data));
    }

    /// <summary>Sohbetin etiketlerini verilen listeyle değiştirir, yeni listeyi döner.</summary>
    [AiAction("storefront.set_conversation_labels", AiAppActionKind.Change, "Site sohbetinin etiketlerini verilen listeyle değiştirir (listede olmayan etiket sohbetten kalkar).", MenuUrl = MenuUrls.StorefrontConversations, CurrentValueAction = "storefront.list_labels", Guidance = "id, Sohbetler’deki (conversations.list) site sohbetinin kimliğidir; labelIds storefront.list_labels sonucundan gelir.")]
    [HttpPost("set-labels")]
    public async Task<ActionResult<ApiResponse<List<Guid>>>> SetLabelsAsync(
        [FromBody] SetStorefrontConversationLabelsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await conversationService.SetLabelsAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<List<Guid>>.Success(data));
    }

    /// <summary>Şirketin sohbet etiketleri.</summary>
    [AiAction("storefront.list_labels", AiAppActionKind.Read, "Site sohbetlerinde kullanılan etiketler.", MenuUrl = MenuUrls.StorefrontConversations)]
    [HttpGet("labels")]
    public async Task<ActionResult<ApiResponse<List<StorefrontChatLabelResponse>>>> GetLabelsAsync(CancellationToken cancellationToken)
    {
        var data = await labelService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<List<StorefrontChatLabelResponse>>.Success(data));
    }

    /// <summary>Kaydı ekler (id boş) ya da günceller.</summary>
    [AiAction("storefront.save_label", AiAppActionKind.Change, "Sohbet etiketi ekler (id boş) ya da adını değiştirir; isList: Sohbetler ekranında ayrı görünüm olarak da gösterilsin mi.", MenuUrl = MenuUrls.StorefrontConversations, CurrentValueAction = "storefront.list_labels")]
    [HttpPost("labels/save")]
    public async Task<ActionResult<ApiResponse<StorefrontChatLabelResponse>>> SaveLabelsAsync(
        [FromBody] SaveStorefrontChatLabelRequest request,
        CancellationToken cancellationToken)
    {
        var data = await labelService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontChatLabelResponse>.Success(data));
    }

    /// <summary>Kaydı siler.</summary>
    [HttpPost("labels/delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteLabelsAsync(
        [FromBody] StorefrontConversationIdRequest request,
        CancellationToken cancellationToken)
    {
        await labelService.DeleteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
