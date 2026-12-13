using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Conversation;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Panel: Sohbetler ekranında mesaj işlemleri (tepki, düzenleme, yıldız, iletme, bağlantı önizleme), ürün kartı ve sesli
/// mesaj gönderme, seçilen sohbetlerle toplu işlem ve dışa aktarma. Şirket oturumdaki kullanıcıdan okunur; başka şirketin
/// sohbeti bulunamadı sayılır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("STOREFRONT_ASSISTANT")]
[ApiController]
[Route("api/[controller]")]
public class StorefrontMessagesController(
    IStorefrontMessageService messageService,
    IStorefrontConversationBulkService bulkService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ziyaretçinin mesajına emoji bırakır; boş değer tepkiyi kaldırır.</summary>
    [HttpPost("reaction")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationMessageResponse>>> SetReactionAsync(
        [FromBody] SetStorefrontMessageReactionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.SetReactionAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Kullanıcının kendi yazdığı mesajı değiştirir; ziyaretçinin penceresinde de değişir.</summary>
    [HttpPost("edit")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationMessageResponse>>> EditAsync(
        [FromBody] EditStorefrontMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.EditAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Mesajı yıldızlar (isStarred: true) ya da yıldızını kaldırır.</summary>
    [HttpPost("star")]
    public async Task<ActionResult<ApiResponse<StorefrontConversationMessageResponse>>> SetStarredAsync(
        [FromBody] SetStorefrontMessageStarredRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.SetStarredAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Mesajı seçilen sohbetlere (en fazla 5) iletir; iletilemeyenlerin nedeni cevapta döner.</summary>
    [HttpPost("forward")]
    public async Task<ActionResult<ApiResponse<ForwardStorefrontMessageResponse>>> ForwardAsync(
        [FromBody] ForwardStorefrontMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.ForwardAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<ForwardStorefrontMessageResponse>.Success(data));
    }

    /// <summary>Mesajdaki ilk bağlantının önizlemesi; önizlenemiyorsa data boştur.</summary>
    [HttpPost("link-preview")]
    public async Task<ActionResult<ApiResponse<StorefrontLinkPreviewResponse?>>> GetLinkPreviewAsync(
        [FromBody] StorefrontMessageIdRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.GetLinkPreviewAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontLinkPreviewResponse?>.Success(data));
    }

    /// <summary>Ürün kartı gönderir; fiyat ve stok siteden canlı okunur.</summary>
    [HttpPost("product")]
    public async Task<ActionResult<ApiResponse<SendStorefrontConversationMessageResponse>>> SendProductAsync(
        [FromBody] SendStorefrontProductRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.SendProductAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SendStorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Sesli mesaj gönderir (base64 WebM / MP4 / OGG).</summary>
    [HttpPost("voice")]
    public async Task<ActionResult<ApiResponse<SendStorefrontConversationMessageResponse>>> SendVoiceAsync(
        [FromBody] SendStorefrontVoiceRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.SendVoiceAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<SendStorefrontConversationMessageResponse>.Success(data));
    }

    /// <summary>Ses kaydının en uzun süresi ve yazıya dökmenin açık olup olmadığı.</summary>
    [HttpGet("voice-settings")]
    public async Task<ActionResult<ApiResponse<StorefrontVoiceSettingsResponse>>> GetVoiceSettingsAsync(CancellationToken cancellationToken)
    {
        var data = await messageService.GetVoiceSettingsAsync(cancellationToken);
        return Ok(ApiResponse<StorefrontVoiceSettingsResponse>.Success(data));
    }

    /// <summary>Seçilen sohbetlere (en fazla 100) aynı işlemi uygular: arşiv, okundu, AI, atama.</summary>
    [HttpPost("bulk")]
    public async Task<ActionResult<ApiResponse<StorefrontBulkActionResponse>>> ExecuteBulkAsync(
        [FromBody] StorefrontBulkActionRequest request,
        CancellationToken cancellationToken)
    {
        var data = await bulkService.ExecuteAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<StorefrontBulkActionResponse>.Success(data));
    }

    /// <summary>Seçilen sohbetlerin (en fazla 100) müşteri ve yazışma bilgisi; panel Excel dosyasını bundan üretir.</summary>
    [HttpPost("export")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StorefrontConversationDetailResponse>>>> ExportAsync(
        [FromBody] ExportStorefrontConversationsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await bulkService.ExportAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StorefrontConversationDetailResponse>>.Success(data));
    }
}
