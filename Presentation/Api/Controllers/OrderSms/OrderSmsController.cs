using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrderSms.Application.DTOs;
using OrderSms.Application.Services;

namespace Api.Controllers.OrderSms;

/// <summary>
/// Panel: E-Ticaret SMS uygulaması. E-ticaret sitesinin bildirimiyle (webhook) durumu değişen siparişlere seçili SMS terminalinden otomatik SMS;
/// sitenin her sipariş durumu için ayrı metin yazılır. Şirket istekte gelmez, oturumdaki kullanıcıdan okunur; başka
/// şirketin kaydı bulunamadı döner.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[AppAccessRequired("ORDER_SMS")]
[ApiController]
[Route("api/[controller]")]
public class OrderSmsController(
    IOrderSmsSettingService settingService,
    IOrderSmsTemplateService templateService,
    IOrderSmsCargoMappingService cargoMappingService,
    IOrderSmsChannelService channelService,
    IOrderSmsMessageService messageService,
    IOrderSmsWebhookEventService webhookEventService,
    IOrderSmsReportService reportService,
    IOrderSmsDispatchService dispatchService) : ControllerBase
{
    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id
            : throw new UnauthorizedAccessException("Kullanıcı kimliği bulunamadı.");

    #region Ayarlar ve durum

    /// <summary>Şirketin ayarı ve seçilebilecek e-ticaret siteleri / SMS terminalleri.</summary>
    [HttpGet("settings")]
    public async Task<ActionResult<ApiResponse<OrderSmsSettingsResponse>>> GetSettingsAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.GetAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<OrderSmsSettingsResponse>.Success(data));
    }

    /// <summary>Ayarı kaydeder. Uygulama açılırsa gönderim o andan başlar; önceki siparişlere SMS gitmez.</summary>
    [HttpPost("settings/save")]
    public async Task<ActionResult<ApiResponse<OrderSmsSettingsResponse>>> SaveSettingsAsync(
        [FromBody] SaveOrderSmsSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await settingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsSettingsResponse>.Success(data));
    }

    /// <summary>Uygulamanın çalışmaya hazır olup olmadığı, bildirim (webhook) durumu ve gönderim sayıları.</summary>
    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<OrderSmsStatusResponse>>> GetStatusAsync(CancellationToken cancellationToken)
    {
        var data = await settingService.GetStatusAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<OrderSmsStatusResponse>.Success(data));
    }

    /// <summary>Seçili SMS terminaliyle deneme SMS'i gönderir (gönderim kayıtlarına yazılmaz).</summary>
    [HttpPost("test-sms")]
    public async Task<ActionResult<ApiResponse<OrderSmsTestResponse>>> SendTestAsync(
        [FromBody] SendOrderSmsTestRequest request,
        CancellationToken cancellationToken)
    {
        var data = await dispatchService.SendTestAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsTestResponse>.Success(data));
    }

    /// <summary>Elle tarama (kaçan bildirimler için); sipariş numarası verilirse yalnız o sipariş değerlendirilir.</summary>
    [HttpPost("run")]
    public async Task<ActionResult<ApiResponse<OrderSmsRunResult>>> RunAsync(
        [FromBody] RunOrderSmsRequest request,
        CancellationToken cancellationToken)
    {
        var data = await dispatchService.RunNowAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsRunResult>.Success(data));
    }

    #endregion

    #region SMS metinleri

    /// <summary>Seçili e-ticaret sitesinin bütün sipariş durumları, şirketin metinleri ve kullanılabilecek yer tutucular.</summary>
    [HttpGet("templates")]
    public async Task<ActionResult<ApiResponse<OrderSmsTemplatesResponse>>> GetTemplatesAsync(CancellationToken cancellationToken)
    {
        var data = await templateService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<OrderSmsTemplatesResponse>.Success(data));
    }

    /// <summary>Seçili sitedeki bir durumun metnini ekler ya da günceller.</summary>
    [HttpPost("templates/save")]
    public async Task<ActionResult<ApiResponse<OrderSmsTemplateResponse>>> SaveTemplateAsync(
        [FromBody] SaveOrderSmsTemplateRequest request,
        CancellationToken cancellationToken)
    {
        var data = await templateService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsTemplateResponse>.Success(data));
    }

    /// <summary>Seçili sitedeki durumların metinlerini tek seferde kaydeder (kurulum sihirbazı); güncel listeyi döner.</summary>
    [HttpPost("templates/save-all")]
    public async Task<ActionResult<ApiResponse<OrderSmsTemplatesResponse>>> SaveAllTemplatesAsync(
        [FromBody] SaveAllOrderSmsTemplatesRequest request,
        CancellationToken cancellationToken)
    {
        var data = await templateService.SaveAllAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsTemplatesResponse>.Success(data));
    }

    #endregion

    #region Kargo eşleme

    /// <summary>Seçili e-ticaret sitesinin kargo firmaları ve uygulamadaki karşılıkları.</summary>
    [HttpGet("cargo-mappings")]
    public async Task<ActionResult<ApiResponse<OrderSmsCargoMappingsResponse>>> GetCargoMappingsAsync(CancellationToken cancellationToken)
    {
        var data = await cargoMappingService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<OrderSmsCargoMappingsResponse>.Success(data));
    }

    /// <summary>Eşlemeyi ekler (Id boşsa) ya da günceller.</summary>
    [HttpPost("cargo-mappings/save")]
    public async Task<ActionResult<ApiResponse<OrderSmsCargoMappingResponse>>> SaveCargoMappingAsync(
        [FromBody] SaveOrderSmsCargoMappingRequest request,
        CancellationToken cancellationToken)
    {
        var data = await cargoMappingService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsCargoMappingResponse>.Success(data));
    }

    /// <summary>Eşlemeyi siler.</summary>
    [HttpPost("cargo-mappings/delete")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteCargoMappingAsync(
        [FromBody] DeleteOrderSmsCargoMappingRequest request,
        CancellationToken cancellationToken)
    {
        await cargoMappingService.DeleteAsync(CurrentUserId, request.Id, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }

    #endregion

    #region Sipariş kaynakları

    /// <summary>Seçili e-ticaret sitesinin sipariş kaynakları (sitenin kendisi, pazaryerleri …) ve SMS açık mı.</summary>
    [HttpGet("channels")]
    public async Task<ActionResult<ApiResponse<OrderSmsChannelsResponse>>> GetChannelsAsync(CancellationToken cancellationToken)
    {
        var data = await channelService.GetAllAsync(CurrentUserId, cancellationToken);
        return Ok(ApiResponse<OrderSmsChannelsResponse>.Success(data));
    }

    /// <summary>Bir sipariş kaynağının SMS'ini açar / kapatır.</summary>
    [HttpPost("channels/save")]
    public async Task<ActionResult<ApiResponse<OrderSmsChannelResponse>>> SaveChannelAsync(
        [FromBody] SaveOrderSmsChannelRequest request,
        CancellationToken cancellationToken)
    {
        var data = await channelService.SaveAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsChannelResponse>.Success(data));
    }

    #endregion

    #region Gönderim kayıtları

    /// <summary>Gönderim kayıtlarının filtreli sayfası (en yeni önce).</summary>
    [HttpPost("messages/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<OrderSmsMessageResponse>>>> GetMessagesPagedAsync(
        [FromBody] OrderSmsMessagePagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await messageService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<OrderSmsMessageResponse>>.Success(data));
    }

    /// <summary>Gönderilmemiş kaydı şimdi yeniden gönderir.</summary>
    [HttpPost("messages/retry")]
    public async Task<ActionResult<ApiResponse<OrderSmsMessageResponse>>> RetryMessageAsync(
        [FromBody] RetryOrderSmsMessageRequest request,
        CancellationToken cancellationToken)
    {
        var data = await dispatchService.RetryAsync(CurrentUserId, request.Id, cancellationToken);
        return Ok(ApiResponse<OrderSmsMessageResponse>.Success(data));
    }

    #endregion

    #region Site bildirimleri

    /// <summary>Siteden gelen sipariş bildirimlerinin (webhook) filtreli sayfası ve SMS sonuçları (en yeni önce; son 30 gün saklanır).</summary>
    [HttpPost("webhook-events/paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<OrderSmsWebhookEventResponse>>>> GetWebhookEventsPagedAsync(
        [FromBody] OrderSmsWebhookEventPagedRequest request,
        CancellationToken cancellationToken)
    {
        var data = await webhookEventService.GetPagedAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<PagedResult<OrderSmsWebhookEventResponse>>.Success(data));
    }

    #endregion

    #region Rapor

    /// <summary>
    /// Gönderim raporu: toplamlar, günlük dağılım, sipariş durumu / SMS terminali kırılımı ve hata nedenleri. Aralık
    /// verilmezse son 30 gün; en fazla 366 gün.
    /// </summary>
    [HttpPost("report")]
    public async Task<ActionResult<ApiResponse<OrderSmsReportResponse>>> GetReportAsync(
        [FromBody] OrderSmsReportRequest request,
        CancellationToken cancellationToken)
    {
        var data = await reportService.GetAsync(CurrentUserId, request, cancellationToken);
        return Ok(ApiResponse<OrderSmsReportResponse>.Success(data));
    }

    #endregion
}
