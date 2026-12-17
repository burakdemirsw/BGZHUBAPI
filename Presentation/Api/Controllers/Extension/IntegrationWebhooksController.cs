using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Extension.Application.DTOs.Webhook;
using Extension.Application.Services.Webhook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Extension;

/// <summary>
/// Eklentilerin (e-ticaret sitesi) gönderdiği bildirimler (webhook):
/// <c>POST api/integrations/{provider}/webhook/{resource}/{token}</c>, ör. <c>ticimax/webhook/order/…</c>,
/// <c>ticimax/webhook/order-created/…</c>, <c>ticimax/webhook/product/…</c>, <c>ticimax/webhook/payment/…</c> ve
/// <c>ticimax/webhook/transfer-notice/…</c>; ikas'ta <c>ikas/webhook/order/…</c>, <c>…/order-created/…</c>, <c>…/product/…</c> ve
/// <c>…/stock/…</c> (adresleri uygulama açılırken ikas'a biz kaydederiz, kullanıcı adı / şifre yoktur). Giriş istemez: bağlantı adresteki gizli anahtardan bulunur, gövdede kullanıcı adı /
/// şifre gelirse onlar da doğrulanır (bilgiler panelde oluşturulur: <c>api/CompanyExtensions/{id}/webhook</c>). Uç
/// <c>[AllowAnonymous]</c> ile tek tek işaretlenir (bkz. OrderTrackingController).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/integrations")]
public class IntegrationWebhooksController(IExtensionWebhookService webhookService) : ControllerBase
{
    /// <summary>
    /// Bildirimi kaydeder ve o türü işleyen uygulamalara verir (sipariş ve yeni sipariş → E-Ticaret SMS; ürün, stok, ödeme,
    /// havale bildirimi ve sipariş → Web Sitesi AI Asistanı; ürün, stok ve sipariş → Akıllı Uyarılar).
    /// Adres bilinmiyorsa 404, anahtar / kullanıcı adı / şifre hatalıysa 401; aksi hâlde 200 (işleyen uygulama yoksa da).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("{provider}/webhook/{resource}/{token}")]
    public async Task<ActionResult<ApiResponse<ExtensionWebhookAckResponse>>> ReceiveAsync(
        string provider, string resource, string token, CancellationToken cancellationToken)
    {
        var request = await WebhookRequestReader.ReadAsync(Request, provider, resource, token, cancellationToken);
        var data = await webhookService.ReceiveAsync(request, cancellationToken);
        return Ok(ApiResponse<ExtensionWebhookAckResponse>.Success(data));
    }
}
