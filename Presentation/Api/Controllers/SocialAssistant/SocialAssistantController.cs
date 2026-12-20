using Ai.Application.Services;
using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Storefront.Application.DTOs.SocialAssistant;
using Storefront.Application.Services;

namespace Api.Controllers.SocialAssistant;

/// <summary>
/// Panel: Sosyal Medya AI Asistanı. Instagram (ileride WhatsApp) mesajlarına AI cevabı; ürün araçları Web Sitesi AI Asistanı ile
/// ortaktır. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur. Mesajların kendisi ve cevapları Sohbetler'dedir (Inbox).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("SOCIAL_ASSISTANT")]
[AiActionApp("Sosyal Medya AI Asistanı")]
[ApiController]
[Route("api/[controller]")]
public class SocialAssistantController(ISocialAssistantSettingService settingService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    /// <summary>Ayarlar, ürünlerin okunabileceği siteler ve bağlı sosyal medya hesapları (her birinde AI açık mı).</summary>
    [AiAction("social_assistant.get_settings", AiAppActionKind.Read, "Asistanın ayarları: ürünlerin okunduğu site, çalışma şekli, mesaj sonu, cevap gecikmesi, fotoğraf / sesli mesaj / kombin / yetkili isteme, özellikler (teslim tahmini, kupon, iade, iptal, sohbetten sipariş …), yönlendirmeler, çalışma saatleri; bağlı sosyal medya hesapları ve her birinde AI açık mı.")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<SocialAssistantSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantSettingsResponse>.Success(await settingService.GetAsync(CurrentUserId, cancellationToken)));

    /// <summary>Ayarları kaydeder (ürün sitesi, çalışma şekli, mesaj, araçlar, yönlendirmeler, mesai saatleri).</summary>
    [AiAction("social_assistant.save_settings", AiAppActionKind.Change, "Asistanın ayarlarını kaydeder (ürün sitesi, çalışma şekli, mesaj sonu, cevap gecikmesi, araçlar, özellikler, yönlendirmeler, çalışma saatleri); sonraki mesajlardan başlayarak geçerlidir.", CurrentValueAction = "social_assistant.get_settings", Guidance = "Bugünkü ayarların tamamını gönder, yalnız istenen alanı değiştir. workingHours, shortcuts ve features gönderilmezse kayıtlı hâli korunur; features'ta bir alan değişecekse features'ın tamamını gönder. companyExtensionId get_settings → sites'tan; boşsa asistan ürün göstermez. assistantMode: sales (satış), service (hizmet), software (yazılım). Özelliklerin ayrıntısı (kupon, teslim süreleri, ödeme yöntemleri, iptal edilebilir durumlar) aynı sitenin Web Sitesi AI Asistanı ayarındadır; get_settings → shared'da hazır olmayan özellik açılsa da çalışmaz, açmadan önce kullanıcıya orada neyin eksik olduğunu söyle. Asistan müşteriye cevap yazdığı için değişikliği kullanıcıya açıkça söyle.")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<SocialAssistantSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveSocialAssistantSettingsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantSettingsResponse>.Success(await settingService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Bir hesapta AI'ı açar / kapatır; açılınca yalnız sonra gelen mesajlara cevap yazılır.</summary>
    [AiAction("social_assistant.set_channel_ai", AiAppActionKind.Change, "Bir sosyal medya hesabında asistanı açar / kapatır; açılınca yalnız bundan sonra gelen mesajlara cevap yazar, kapanınca mesajlar temsilciye kalır.", CurrentValueAction = "social_assistant.get_settings", Guidance = "companyExtensionId get_settings → channels'tan (hesabın adıyla eşleştir). Bağlantısı kopmuş (isConnected false) hesaba mesaj gelmez, asistan açılsa da cevap yazamaz; bunu kullanıcıya söyle, bağlantı Eklentiler'den yenilenir.")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("channels/save")]
    public async Task<ActionResult<ApiResponse<SocialAssistantChannelResponse>>> SetChannelAsync(
        [FromBody] SetSocialAssistantChannelRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantChannelResponse>.Success(await settingService.SetChannelAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Asistanın cevap yazmadığı hesaplar.</summary>
    [AiAction("social_assistant.list_blocked_accounts", AiAppActionKind.Read, "Asistanın cevap yazmadığı (engellenen) sosyal medya hesapları ve notları.")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpGet("blocked-accounts")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SocialAssistantBlockedAccountResponse>>>> GetBlockedAccountsAsync(CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<SocialAssistantBlockedAccountResponse>>.Success(await settingService.GetBlockedAccountsAsync(CurrentUserId, cancellationToken)));

    /// <summary>Hesabı engeller: asistan bu hesabın mesajlarına cevap yazmaz, mesajlar temsilciye kalır.</summary>
    [AiAction("social_assistant.block_account", AiAppActionKind.Change, "Hesabı engeller: asistan bu hesabın mesajlarına cevap yazmaz, mesajlar temsilciye kalır.", CurrentValueAction = "social_assistant.list_blocked_accounts", Guidance = "username kanaldaki kullanıcı adıdır (\"@\" ile ya da profil bağlantısı da olur). channelCode boşsa Instagram. note isteğe bağlı kısa açıklama (neden engellendi).")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("blocked-accounts/add")]
    public async Task<ActionResult<ApiResponse<SocialAssistantBlockedAccountResponse>>> AddBlockedAccountAsync(
        [FromBody] AddSocialAssistantBlockedAccountRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<SocialAssistantBlockedAccountResponse>.Success(await settingService.AddBlockedAccountAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Hesabın engelini kaldırır.</summary>
    [AiAction("social_assistant.unblock_account", AiAppActionKind.Change, "Hesabın engelini kaldırır; asistan bu hesabın sonraki mesajlarına yeniden cevap yazar.", CurrentValueAction = "social_assistant.list_blocked_accounts", Guidance = "id social_assistant.list_blocked_accounts sonucundan gelir.")]
    [MenuAccessRequired(MenuUrls.SocialAssistantSettings)]
    [HttpPost("blocked-accounts/delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<bool>>> RemoveBlockedAccountAsync(Guid id, CancellationToken cancellationToken)
    {
        await settingService.RemoveBlockedAccountAsync(CurrentUserId, id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
