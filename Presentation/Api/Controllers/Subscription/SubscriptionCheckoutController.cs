using System.Security.Claims;
using Api.Common;
using Api.Common.Models;
using Application.DTOs.Billing;
using Application.Services;
using Domain.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Subscription;

/// <summary>Uygulama lisansı / AI kredisi için kartla ödeme (PayTR iFrame).</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = "Admin")]
public class SubscriptionCheckoutController(ISubscriptionCheckoutService service, IClientAppUrlResolver clientAppUrlResolver) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Ödenecek tutar: kur, KDV ve toplam.</summary>
    [HttpPost("quote")]
    public async Task<ActionResult<ApiResponse<CheckoutQuoteResponse>>> GetQuote([FromBody] CheckoutItemRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CheckoutQuoteResponse>.Success(await service.GetQuoteAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Ödeme kaydı açar ve PayTR formunun adresini döner.</summary>
    [HttpPost("start")]
    public async Task<ActionResult<ApiResponse<StartCheckoutResponse>>> Start([FromBody] StartCheckoutRequest request, CancellationToken cancellationToken)
    {
        var userIp = ClientIp.Get(HttpContext)?.ToString() ?? throw AppErrors.PaymentFormUnavailable;
        var cardReturnUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}/api/SubscriptionCheckout/return";
        return Ok(ApiResponse<StartCheckoutResponse>.Success(await service.StartAsync(CurrentUserId, request, userIp, cardReturnUrl, cancellationToken)));
    }

    /// <summary>
    /// Kart kaydedilerek ödemede (PayTR Direkt API) PayTR'nin müşteriyi döndürdüğü adres: tarayıcıyı ödemenin sonucunu gösteren
    /// Abonelik ve Kredi ekranına yönlendirir (303, POST'la gelse de panel GET'le açılır). Ödemenin sonucunu bildirim verir, bu
    /// adres yalnız yönlendirir.
    /// </summary>
    [AllowAnonymous]
    [AcceptVerbs("GET", "POST")]
    [Route("return/{paymentId:guid}")]
    public IActionResult ReturnToPanel(Guid paymentId)
    {
        Response.Headers.Location = clientAppUrlResolver.BuildUrl($"/subscription?payment={paymentId}");
        return StatusCode(StatusCodes.Status303SeeOther);
    }

    /// <summary>Havale bildirimi: ödeme kaydı açılır, Sistem Yöneticisi onaylayınca lisans / kredi tanımlanır.</summary>
    [HttpPost("bank-transfer")]
    public async Task<ActionResult<ApiResponse<BankTransferReportResponse>>> ReportBankTransfer(
        [FromBody] StartCheckoutRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<BankTransferReportResponse>.Success(await service.ReportBankTransferAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>Ödemenin sonucu; müşteri PayTR'den dönünce ekran bunu sorar.</summary>
    [HttpGet("status/{paymentId:guid}")]
    public async Task<ActionResult<ApiResponse<CheckoutStatusResponse>>> GetStatus(Guid paymentId, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CheckoutStatusResponse>.Success(await service.GetStatusAsync(CurrentUserId, paymentId, cancellationToken)));

    /// <summary>
    /// Deneme ortamı: ödemenin sonucunu PayTR bildiriminin yerine verir (başarılıysa lisans / kredi tanımlanır). Yalnız
    /// Lisanslar &gt; Kartla Ödeme'deki deneme listesinde e-postası olan kullanıcı.
    /// </summary>
    [HttpPost("simulate/{paymentId:guid}")]
    public async Task<ActionResult<ApiResponse<CheckoutStatusResponse>>> SimulateResult(
        Guid paymentId, [FromBody] SimulatePaymentRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<CheckoutStatusResponse>.Success(await service.SimulateResultAsync(CurrentUserId, paymentId, request, cancellationToken)));

    /// <summary>Deneme ortamı: şirketin AI kredisini harcar (LOW: uyarı sınırının altına, ALL: hepsini).</summary>
    [HttpPost("simulate/credit-usage")]
    public async Task<ActionResult<ApiResponse<AiCreditStatus?>>> SimulateCreditUsage(
        [FromBody] SimulateCreditUsageRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<AiCreditStatus?>.Success(await service.SimulateCreditUsageAsync(CurrentUserId, request, cancellationToken)));

    /// <summary>
    /// PayTR Bildirim URL'si (Mağaza Paneli &gt; Destek &amp; Kurulum &gt; Ayarlar). Giriş istemez, imzayla doğrulanır. PayTR
    /// düz "OK" yanıtı bekler; başka yanıtta bildirimi yeniden gönderir.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("paytr-callback")]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> PayTrCallback([FromForm] IFormCollection form, CancellationToken cancellationToken)
    {
        var accepted = await service.HandleCallbackAsync(new PayTrCallback(
            form["merchant_oid"].ToString(),
            form["status"].ToString(),
            form["total_amount"].ToString(),
            form["hash"].ToString(),
            form["test_mode"].ToString(),
            form["failed_reason_msg"].ToString(),
            form["failed_reason_code"].ToString(),
            // Kart kaydedilerek ödemede PayTR kullanıcının kart anahtarını (utoken) da gönderir
            form["utoken"].ToString()), cancellationToken);
        return accepted ? Content("OK", "text/plain") : BadRequest();
    }
}
