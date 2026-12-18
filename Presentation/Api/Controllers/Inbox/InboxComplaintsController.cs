using Api.Common;
using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Inbox;

/// <summary>
/// Sohbetler'deki müşteri şikâyetleri: firmanın şikâyet tipleri ve konuşmalara bağlı kayıtlar (tip + açıklama). Şirket istekte
/// gelmez, oturumdaki kullanıcıdan okunur; kullanıcı yalnız görebildiği kanalların konuşmalarındaki şikâyetleri görür ve
/// değiştirir. Site asistanı (AI) da müşteri şikâyet edince kendiliğinden kaydeder (IConversationComplaintRecorder).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[AiActionApp("Sohbetler")]
[Route("api/[controller]")]
public class InboxComplaintsController(IInboxComplaintService complaintService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    // ── Tipler ──

    /// <summary>Firmanın şikâyet tipleri (pasifler dahil) ve her tipteki şikâyet sayısı.</summary>
    [AiAction("conversations.list_complaint_types", AiAppActionKind.Read, "Müşteri şikâyetlerinin tipleri (başlıkları), aktif mi ve her tipte kaç şikâyet olduğu.", MenuUrl = MenuUrls.Conversations)]
    [HttpGet("types")]
    public async Task<ActionResult<ApiResponse<List<InboxComplaintTypeResponse>>>> GetTypesAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<List<InboxComplaintTypeResponse>>.Success(await complaintService.GetTypesAsync(CurrentUserId, cancellationToken)));

    /// <summary>Şikâyet tipi ekler; ad firmada tekildir.</summary>
    [AiAction("conversations.create_complaint_type", AiAppActionKind.Change, "Müşteri şikâyetleri için yeni tip (başlık) ekler, örn. \"Ulaşılamıyor / dönüş yok\".", MenuUrl = MenuUrls.Conversations, CurrentValueAction = "conversations.list_complaint_types")]
    [HttpPost("types/create")]
    public async Task<ActionResult<ApiResponse<InboxComplaintTypeResponse>>> CreateTypeAsync(
        [FromBody] CreateInboxComplaintTypeRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxComplaintTypeResponse>.Success(await complaintService.CreateTypeAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Tipin adını değiştirir ya da aktif / pasif yapar.</summary>
    [AiAction("conversations.update_complaint_type", AiAppActionKind.Change, "Şikâyet tipinin adını değiştirir ya da aktif / pasif yapar.", MenuUrl = MenuUrls.Conversations, CurrentValueAction = "conversations.list_complaint_types", Guidance = "Bugünkü adı ve durumu gönder, yalnız istenen alanı değiştir. Pasif tip yeni şikâyette seçilmez, eski kayıtlarda görünür.")]
    [HttpPost("types/update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<InboxComplaintTypeResponse>>> UpdateTypeAsync(
        Guid id, [FromBody] UpdateInboxComplaintTypeRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxComplaintTypeResponse>.Success(await complaintService.UpdateTypeAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Kullanılmayan tipi siler; şikâyeti olan tip silinmez.</summary>
    [HttpPost("types/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteTypeAsync(Guid id, CancellationToken cancellationToken)
    {
        await complaintService.DeleteTypeAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    // ── Şikâyetler ──

    /// <summary>Şikâyetler, en yeni önce; konuşma ya da tarih aralığıyla süzülür.</summary>
    [AiAction("conversations.list_complaints", AiAppActionKind.Read, "Sohbetlerde kaydedilen müşteri şikâyetleri: tip, açıklama, müşteri, hesap, kim kaydetti (AI ya da kullanıcı), tarih, çözümlendi mi (kim, ne zaman).", MenuUrl = MenuUrls.Conversations, Guidance = "conversationId verilirse yalnız o konuşmanınkiler gelir (kimlik conversations.list sonucundan). startDate / endDate yyyy-MM-dd, ikisi de dahil. isResolved false: yalnız çözümlenmemişler, true: yalnız çözümlenmişler; verilmezse hepsi.")]
    [HttpPost("list")]
    public async Task<ActionResult<ApiResponse<List<InboxComplaintResponse>>>> GetListAsync(
        [FromBody] InboxComplaintListRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<List<InboxComplaintResponse>>.Success(await complaintService.GetListAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Konuşmaya şikâyet kaydeder.</summary>
    [AiAction("conversations.record_complaint", AiAppActionKind.Change, "Bir konuşmadaki müşteri şikâyetini tip ve açıklamayla kaydeder.", MenuUrl = MenuUrls.Conversations, Guidance = "conversationId conversations.list sonucundan, typeId conversations.list_complaint_types sonucundan gelir; uyan tip yoksa typeId boş bırakılır. Açıklama şikâyeti kısaca anlatır (ne oldu, hangi kanal / sipariş); telefon, adres yazılmaz.")]
    [HttpPost("create")]
    public async Task<ActionResult<ApiResponse<InboxComplaintResponse>>> CreateAsync(
        [FromBody] CreateInboxComplaintRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxComplaintResponse>.Success(await complaintService.CreateAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Şikâyetin tipini ya da açıklamasını değiştirir.</summary>
    [AiAction("conversations.update_complaint", AiAppActionKind.Change, "Kayıtlı müşteri şikâyetinin tipini ya da açıklamasını değiştirir.", MenuUrl = MenuUrls.Conversations, CurrentValueAction = "conversations.list_complaints", Guidance = "Bugünkü tipi ve açıklamayı gönder, yalnız istenen alanı değiştir.")]
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<InboxComplaintResponse>>> UpdateAsync(
        Guid id, [FromBody] UpdateInboxComplaintRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxComplaintResponse>.Success(await complaintService.UpdateAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Şikâyeti çözümlendi ya da çözümlenmedi olarak işaretler.</summary>
    [AiAction("conversations.set_complaint_resolved", AiAppActionKind.Change, "Müşteri şikâyetini çözümlendi ya da çözümlenmedi olarak işaretler.", MenuUrl = MenuUrls.Conversations, CurrentValueAction = "conversations.list_complaints", Guidance = "Kimlik conversations.list_complaints sonucundan gelir. isResolved true: çözümlendi, false: yeniden çözümlenmedi.")]
    [HttpPost("set-resolved/{id:guid}")]
    public async Task<ActionResult<ApiResponse<InboxComplaintResponse>>> SetResolvedAsync(
        Guid id, [FromBody] SetInboxComplaintResolvedRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<InboxComplaintResponse>.Success(await complaintService.SetResolvedAsync(CurrentUserId, id, request, cancellationToken)));

    /// <summary>Şikâyet kaydını siler.</summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await complaintService.DeleteAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
