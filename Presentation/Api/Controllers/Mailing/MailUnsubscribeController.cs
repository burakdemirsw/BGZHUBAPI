using Api.Common.Models;
using Application.DTOs.Mailing;
using Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Mailing;

/// <summary>
/// Duyuru ve tanıtım maillerindeki "almak istemiyorum" bağlantısı. Giriş istemez: kişi, maildeki tahmin edilemeyen
/// anahtarla tanınır; adresi açık dönmez. Abonelik, ödeme ve giriş mailleri bundan etkilenmez.
/// </summary>
[AllowAnonymous]
[ApiController]
[Route("api/[controller]")]
public class MailUnsubscribeController(IMailDeliveryService deliveryService) : ControllerBase
{
    /// <summary>Adresin şu anki durumu; bir şey değiştirmez (mail programları bağlantıları kendiliğinden açabilir).</summary>
    [HttpPost("get")]
    public async Task<ActionResult<ApiResponse<MailUnsubscribeResponse>>> GetAsync([FromBody] MailUnsubscribeRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<MailUnsubscribeResponse>.Success(await deliveryService.GetUnsubscribeStateAsync(request.Token, cancellationToken)));

    [HttpPost("leave")]
    public async Task<ActionResult<ApiResponse<MailUnsubscribeResponse>>> LeaveAsync([FromBody] MailUnsubscribeRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<MailUnsubscribeResponse>.Success(await deliveryService.SetUnsubscribedAsync(request.Token, true, cancellationToken)));

    /// <summary>Yanlışlıkla çıkan kişi listeye döner.</summary>
    [HttpPost("rejoin")]
    public async Task<ActionResult<ApiResponse<MailUnsubscribeResponse>>> RejoinAsync([FromBody] MailUnsubscribeRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<MailUnsubscribeResponse>.Success(await deliveryService.SetUnsubscribedAsync(request.Token, false, cancellationToken)));
}
