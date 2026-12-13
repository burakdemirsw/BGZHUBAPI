using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Inbox;

/// <summary>
/// Mesaj Merkezi: bütün kanalların (pazaryeri soruları, web sitesi sohbeti) konuşmaları tek listede. Şirket istekte gelmez,
/// oturumdaki kullanıcıdan okunur. Kullanıcı yalnız kendi ekranını görebildiği kanalların konuşmalarını görür
/// (InboxAccessService); uygulama aboneliği de orada, kanal bazında bakılır. Canlı güncelleme /hubs/inbox üzerindendir.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class InboxController(IInboxService inboxService) : ControllerBase
{
    /// <summary>Dosya isteğinin sınırı; dosyanın kendi sınırı kanalın servisindedir.</summary>
    private const long MaxFileRequestBytes = 30 * 1024 * 1024;

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Firmanın mesaj aldığı hesaplar: yapılabilen işlemler, cevap bekleyen ve okunmamış sayıları.</summary>
    [HttpGet("channels")]
    public async Task<ActionResult<ApiResponse<List<InboxChannelResponse>>>> GetChannelsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<InboxChannelResponse>>.Success(await inboxService.GetChannelsAsync(CurrentUserId, cancellationToken)));

    /// <summary>Konuşma listesi ve görünüm sayıları.</summary>
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<InboxConversationListResponse>>> GetListAsync(
        [FromBody] InboxConversationListRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxConversationListResponse>.Success(await inboxService.GetListAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Konuşmanın mesajları, yan bilgisi ve kişinin başka konuşmaları.</summary>
    [HttpPost("detail")]
    public async Task<ActionResult<ApiResponse<InboxConversationDetailResponse>>> GetDetailAsync(
        [FromBody] InboxConversationIdRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxConversationDetailResponse>.Success(await inboxService.GetDetailAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Cevabı konuşmanın geldiği hesaptan gönderir.</summary>
    [HttpPost("send")]
    public async Task<ActionResult<ApiResponse<InboxConversationDetailResponse>>> SendAsync(
        [FromBody] SendInboxMessageRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxConversationDetailResponse>.Success(await inboxService.SendAsync(CurrentUserId, request, null, cancellationToken)));

    /// <summary>Dosya gönderir (multipart: id, file; isteğe bağlı text, replyToMessageId, clientMessageId).</summary>
    [HttpPost("send-file")]
    [RequestSizeLimit(MaxFileRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileRequestBytes)]
    public async Task<ActionResult<ApiResponse<InboxConversationDetailResponse>>> SendFileAsync(
        [FromForm] Guid id,
        IFormFile file,
        [FromForm] string? text,
        [FromForm] Guid? replyToMessageId,
        [FromForm] Guid? clientMessageId,
        CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var data = await inboxService.SendAsync(
            CurrentUserId,
            new SendInboxMessageRequest(id, text, replyToMessageId, clientMessageId),
            new InboxOutgoingFile(file.FileName, file.Length, stream),
            cancellationToken);
        return Ok(ApiResponse<InboxConversationDetailResponse>.Success(data));
    }

    /// <summary>Mesajı müşterinin ekranından da siler (destekleyen kanalda); geri alınamaz.</summary>
    [HttpPost("delete-message")]
    public async Task<ActionResult<ApiResponse<InboxConversationDetailResponse>>> DeleteMessageAsync(
        [FromBody] DeleteInboxMessageRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxConversationDetailResponse>.Success(await inboxService.DeleteMessageAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>AI ile cevap taslağı hazırlar; göndermez.</summary>
    [HttpPost("draft")]
    public async Task<ActionResult<ApiResponse<InboxDraftResponse>>> CreateDraftAsync(
        [FromBody] InboxConversationIdRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxDraftResponse>.Success(await inboxService.CreateDraftAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Konuşmanın kanalındaki hızlı yanıtlar.</summary>
    [HttpPost("quick-replies")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<InboxQuickReplyResponse>>>> GetQuickRepliesAsync(
        [FromBody] InboxConversationIdRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<InboxQuickReplyResponse>>.Success(await inboxService.GetQuickRepliesAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Temsilci yazıyor: destekleyen kanalda müşteriye birkaç saniye görünür, kaydedilmez.</summary>
    [HttpPost("typing")]
    public async Task<ActionResult<ApiResponse<bool>>> NotifyTypingAsync(
        [FromBody] InboxConversationIdRequest request, CancellationToken cancellationToken)
    {
        await inboxService.NotifyTypingAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    /// <summary>Konuşmanın atanabileceği kullanıcılar.</summary>
    [HttpGet("assignees")]
    public async Task<ActionResult<ApiResponse<List<InboxAssigneeResponse>>>> GetAssigneesAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<InboxAssigneeResponse>>.Success(await inboxService.GetAssigneesAsync(CurrentUserId, cancellationToken)));

    /// <summary>Okundu (isUnread: false) ya da okunmadı işaretler.</summary>
    [HttpPost("read")]
    public Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> SetUnreadAsync(
        [FromBody] SetInboxUnreadRequest request, CancellationToken cancellationToken)
        => ChangeStateAsync(request.Id, new InboxStateChange(request.IsUnread ? InboxStateChangeKind.Unread : InboxStateChangeKind.Read), cancellationToken);

    /// <summary>Konuşmada AI'yı durdurur ya da yeniden açar (destekleyen kanalda).</summary>
    [HttpPost("ai")]
    public Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> SetAiPausedAsync(
        [FromBody] SetInboxAiPausedRequest request, CancellationToken cancellationToken)
        => ChangeStateAsync(request.Id, new InboxStateChange(InboxStateChangeKind.AiPause, request.IsAiPaused), cancellationToken);

    /// <summary>Kullanıcıya atar; assigneeId null ise atamayı kaldırır.</summary>
    [HttpPost("assign")]
    public Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> AssignAsync(
        [FromBody] AssignInboxConversationRequest request, CancellationToken cancellationToken)
        => ChangeStateAsync(request.Id, new InboxStateChange(InboxStateChangeKind.Assign, AssigneeId: request.AssigneeId), cancellationToken);

    /// <summary>Arşive kaldırır ya da arşivden çıkarır.</summary>
    [HttpPost("archive")]
    public Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> SetArchivedAsync(
        [FromBody] SetInboxArchivedRequest request, CancellationToken cancellationToken)
        => ChangeStateAsync(request.Id, new InboxStateChange(InboxStateChangeKind.Archive, request.IsArchived), cancellationToken);

    /// <summary>Listenin başına sabitler ya da sabitlemeyi kaldırır.</summary>
    [HttpPost("pin")]
    public Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> SetPinnedAsync(
        [FromBody] SetInboxPinnedRequest request, CancellationToken cancellationToken)
        => ChangeStateAsync(request.Id, new InboxStateChange(InboxStateChangeKind.Pin, request.IsPinned), cancellationToken);

    private async Task<ActionResult<ApiResponse<InboxConversationListItemResponse>>> ChangeStateAsync(
        Guid id, InboxStateChange change, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxConversationListItemResponse>.Success(await inboxService.ChangeStateAsync(CurrentUserId, id, change, cancellationToken)));
}
