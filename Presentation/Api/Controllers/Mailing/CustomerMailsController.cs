using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Mailing;

/// <summary>Müşteri Mailleri ekranı: şablonlar, toplu gönderim ve gönderim geçmişi (yalnız Sistem Yöneticisi).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
public class CustomerMailsController(
    IMailTemplateService templateService,
    IMailCampaignService campaignService,
    IMailAudienceService audienceService,
    IMailDeliveryService deliveryService) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // ══════════════ Şablonlar ══════════════

    /// <summary>Hazır şablonlar (panelde değiştirilmiş hâliyle) ve eklenen şablonlar.</summary>
    [HttpPost("templates/list")]
    public async Task<ActionResult<ApiResponse<List<MailTemplateResponse>>>> GetTemplatesAsync(CancellationToken cancellationToken)
    {
        var data = await templateService.GetListAsync(cancellationToken);
        return Ok(ApiResponse<List<MailTemplateResponse>>.Success(data, data.Count));
    }

    /// <summary>Hazır şablonu değiştirir (Code), eklenen şablonu düzeltir (Id) ya da yeni şablon ekler.</summary>
    [HttpPost("templates/save")]
    public async Task<ActionResult<ApiResponse<object>>> SaveTemplateAsync([FromBody] SaveMailTemplateRequest request, CancellationToken cancellationToken)
    {
        await templateService.SaveAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Şablon kaydedildi."));
    }

    /// <summary>Hazır şablonu varsayılan metnine döndürür, eklenen şablonu siler.</summary>
    [HttpPost("templates/remove")]
    public async Task<ActionResult<ApiResponse<object>>> RemoveTemplateAsync([FromBody] RemoveMailTemplateRequest request, CancellationToken cancellationToken)
    {
        await templateService.RemoveAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Şablon kaldırıldı."));
    }

    /// <summary>Mailin örnek bilgilerle görünümü.</summary>
    [HttpPost("preview")]
    public ActionResult<ApiResponse<MailPreviewResponse>> Preview([FromBody] MailPreviewRequest request) =>
        Ok(ApiResponse<MailPreviewResponse>.Success(templateService.Preview(request)));

    /// <summary>Mailin örnek bilgilerle hâlini oturumdaki kullanıcının kendi adresine gönderir.</summary>
    [HttpPost("send-test")]
    public async Task<ActionResult<ApiResponse<object>>> SendTestAsync([FromBody] MailPreviewRequest request, CancellationToken cancellationToken)
    {
        await templateService.SendTestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Deneme maili gönderildi."));
    }

    // ══════════════ Toplu gönderim ══════════════

    [HttpPost("campaigns/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MailCampaignResponse>>>> GetCampaignsAsync([FromBody] MailCampaignListRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PagedResult<MailCampaignResponse>>.Success(await campaignService.GetPagedAsync(request, cancellationToken)));

    /// <summary>Seçilen kitlede kaç şirket ve kaç kişi olduğu.</summary>
    [HttpPost("audience")]
    public async Task<ActionResult<ApiResponse<MailAudienceResponse>>> GetAudienceAsync([FromBody] MailAudienceRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<MailAudienceResponse>.Success(await audienceService.GetSummaryAsync(request, cancellationToken)));

    /// <summary>Taslağı kaydeder; kaydın Id'si döner.</summary>
    [HttpPost("campaigns/save")]
    public async Task<ActionResult<ApiResponse<Guid>>> SaveCampaignAsync([FromBody] SaveMailCampaignRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<Guid>.Success(await campaignService.SaveAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Taslağı hemen ya da verilen tarihte gönderilmek üzere sıraya alır.</summary>
    [HttpPost("campaigns/send")]
    public async Task<ActionResult<ApiResponse<object>>> SendCampaignAsync([FromBody] SendMailCampaignRequest request, CancellationToken cancellationToken)
    {
        await campaignService.SendAsync(request, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Gönderim sıraya alındı."));
    }

    /// <summary>Zamanlanmış gönderimi taslağa döndürür, süren gönderimi durdurur.</summary>
    [HttpPost("campaigns/cancel")]
    public async Task<ActionResult<ApiResponse<object>>> CancelCampaignAsync([FromBody] MailCampaignIdRequest request, CancellationToken cancellationToken)
    {
        await campaignService.CancelAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Gönderim durduruldu."));
    }

    /// <summary>Mailin ulaşmadığı alıcılara yeniden gönderir.</summary>
    [HttpPost("campaigns/retry-failed")]
    public async Task<ActionResult<ApiResponse<object>>> RetryFailedAsync([FromBody] MailCampaignIdRequest request, CancellationToken cancellationToken)
    {
        await campaignService.RetryFailedAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Ulaşmayan mailler yeniden sıraya alındı."));
    }

    /// <summary>Taslağı siler.</summary>
    [HttpPost("campaigns/delete")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteCampaignAsync([FromBody] MailCampaignIdRequest request, CancellationToken cancellationToken)
    {
        await campaignService.DeleteAsync(request.Id, cancellationToken);
        return Ok(ApiResponse<object>.NoContent("Taslak silindi."));
    }

    // ══════════════ Gönderim geçmişi ══════════════

    /// <summary>Kime hangi mailin gittiği: toplu mailler ve kendiliğinden giden mailler.</summary>
    [HttpPost("deliveries/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MailDeliveryResponse>>>> GetDeliveriesAsync([FromBody] MailDeliveryListRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<PagedResult<MailDeliveryResponse>>.Success(await deliveryService.GetPagedAsync(request, cancellationToken)));
}
