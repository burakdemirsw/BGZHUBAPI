using System;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;

namespace Api.Controllers.OrderTracking;

/// <summary>
/// Müşteriye açık sipariş takip ekranı. Müşteri oturum açmadan sipariş numarasıyla
/// siparişinin durumunu ve kargo bilgisini görür, uygunsa iade talebi açar.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("order-tracking")]
public class OrderTrackingController : ControllerBase
{
    private readonly IOrderTrackingService _orderTrackingService;
    private readonly IWmsReturnCatalogQueryService _returnCatalogQueryService;
    private readonly IWmsOrderTrackingSettingResolver _settingResolver;
    private readonly IWmsReturnClaimService _returnClaimService;

    public OrderTrackingController(
        IOrderTrackingService orderTrackingService,
        IWmsReturnCatalogQueryService returnCatalogQueryService,
        IWmsOrderTrackingSettingResolver settingResolver,
        IWmsReturnClaimService returnClaimService)
    {
        _orderTrackingService = orderTrackingService;
        _returnCatalogQueryService = returnCatalogQueryService;
        _settingResolver = settingResolver;
        _returnClaimService = returnClaimService;
    }

    /// <summary>
    /// Doğrulama ekranında gösterilen marka adı ve logosu. Sipariş doğrulanmadan önce çağrılır.
    /// </summary>
    [HttpGet("brand/{companyId:guid}/{extensionId:guid}")]
    public async Task<ActionResult<ApiResponse<WmsOrderTrackingBrandResponse>>> GetBrandAsync(
        Guid companyId,
        Guid extensionId,
        CancellationToken cancellationToken)
    {
        var data = await _settingResolver.ResolveAsync(companyId, cancellationToken);
        return data is null
            ? NotFound(ApiResponse<WmsOrderTrackingBrandResponse>.NotFound("Şirket bulunamadı."))
            : Ok(ApiResponse<WmsOrderTrackingBrandResponse>.Success(data));
    }

    /// <summary>
    /// Sipariş sorgulama: sorgulama tablosunda görünen alanları döner (sipariş, müşteri, tarih,
    /// durum, kargo firması, takip numarası). Ürün satırları ve tutarlar bu uçta dönmez,
    /// doğrulama sonrası detay ucundadır.
    /// </summary>
    [HttpGet("{companyId:guid}/{extensionId:guid}/{orderNo}")]
    public async Task<ActionResult<ApiResponse<OrderTrackingSummaryResponse>>> GetOrderAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingService.GetOrderAsync(companyId, extensionId, orderNo, cancellationToken);
        return Ok(ApiResponse<OrderTrackingSummaryResponse>.Success(data));
    }

    /// <summary>
    /// Sipariş detayı: tutarlar, teslimat adresi ve ürün satırları.
    /// </summary>
    [HttpGet("{companyId:guid}/{extensionId:guid}/{orderNo}/detail")]
    public async Task<ActionResult<ApiResponse<OrderTrackingDetailResponse>>> GetOrderDetailAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingService.GetOrderDetailAsync(companyId, extensionId, orderNo, cancellationToken);
        return Ok(ApiResponse<OrderTrackingDetailResponse>.Success(data));
    }

    /// <summary>
    /// Sipariş numarası için doğrulama kodu üretir; kod müşteriye SMS ile gider, yanıtta dönmez.
    /// </summary>
    [HttpPost("{companyId:guid}/{extensionId:guid}/{orderNo}/verification-code")]
    public async Task<ActionResult<ApiResponse<OrderTrackingVerificationResponse>>> SendVerificationCodeAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        CancellationToken cancellationToken)
    {
        // SMS sağlayıcısı şirketin takip ekranı ayarından gelir; boşsa aktif SMS extension'ı kullanılır.
        var setting = await _settingResolver.ResolveAsync(companyId, cancellationToken);
        var data = await _orderTrackingService.SendVerificationCodeAsync(
            companyId, extensionId, orderNo, setting?.SmsExtensionCode, cancellationToken);
        return Ok(ApiResponse<OrderTrackingVerificationResponse>.Success(data));
    }

    /// <summary>
    /// Müşterinin girdiği kodu doğrular; doğruysa siparişin detayını (tutarlar, adres, ürünler) döner.
    /// </summary>
    [HttpPost("{companyId:guid}/{extensionId:guid}/{orderNo}/verify")]
    public async Task<ActionResult<ApiResponse<OrderTrackingDetailResponse>>> VerifyAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        [FromBody] VerifyOrderTrackingRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _orderTrackingService.VerifyAsync(companyId, extensionId, orderNo, request.Key, cancellationToken);
        return Ok(ApiResponse<OrderTrackingDetailResponse>.Success(data));
    }

    /// <summary>
    /// Şirketin tanımladığı iade sebepleri (aktif olanlar, sıralı).
    /// </summary>
    [HttpGet("{companyId:guid}/return-reasons")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnReasonOptionResponse>>>> GetReturnReasonsAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogQueryService.GetReturnReasonsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<WmsReturnReasonOptionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade paketi teslim alınınca yapılacak işlem seçenekleri (para iadesi, hediye çeki, değişim).
    /// </summary>
    [HttpGet("{companyId:guid}/after-return-actions")]
    public async Task<ActionResult<ApiResponse<List<WmsAfterReturnActionOptionResponse>>>> GetAfterReturnActionsAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogQueryService.GetAfterReturnActionsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<WmsAfterReturnActionOptionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade talebi açılmadan önce müşteriye gösterilecek maddeler (sıralı).
    /// </summary>
    [HttpGet("{companyId:guid}/before-claim-instructions")]
    public async Task<ActionResult<ApiResponse<List<WmsBeforeClaimInstructionResponse>>>> GetBeforeClaimInstructionsAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var data = await _returnCatalogQueryService.GetBeforeClaimInstructionsAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<WmsBeforeClaimInstructionResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// Siparişe iade talebi açar. Aynı sipariş için iptal edilmemiş bir talep varsa yenisi açılmaz.
    /// Yanıt: takip kodu ve paketin hangi kargoya, hangi müşteri numarasıyla, hangi tarihe kadar verileceği.
    /// </summary>
    [HttpPost("{companyId:guid}/{extensionId:guid}/{orderNo}/return-claim")]
    public async Task<ActionResult<ApiResponse<WmsReturnClaimResultResponse>>> CreateReturnClaimAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        [FromBody] CreateWmsReturnClaimRequest request,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.CreateAsync(
            companyId, extensionId, orderNo, request, HttpContext.Connection.RemoteIpAddress?.ToString(), cancellationToken);

        return Ok(ApiResponse<WmsReturnClaimResultResponse>.Success(data));
    }

    /// <summary>
    /// Siparişe açılmış iade taleplerini ürün satırlarıyla listeler (en yeni önce).
    /// </summary>
    [HttpGet("{companyId:guid}/{extensionId:guid}/{orderNo}/return-claims")]
    public async Task<ActionResult<ApiResponse<List<WmsReturnClaimListResponse>>>> GetReturnClaimsAsync(
        Guid companyId,
        Guid extensionId,
        string orderNo,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.GetByOrderAsync(companyId, extensionId, orderNo, cancellationToken);
        return Ok(ApiResponse<List<WmsReturnClaimListResponse>>.Success(data, data.Count));
    }

    /// <summary>
    /// İade paketinin gönderilebileceği kargo şirketleri (kod, ad, logo, anlaşmalı müşteri no, hesap ünvanı).
    /// </summary>
    [HttpGet("{companyId:guid}/cargo-companies")]
    public async Task<ActionResult<ApiResponse<List<WmsCargoCompanyResponse>>>> GetCargoCompaniesAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var data = await _returnClaimService.GetCargoCompaniesAsync(companyId, cancellationToken);
        return Ok(ApiResponse<List<WmsCargoCompanyResponse>>.Success(data, data.Count));
    }
}
