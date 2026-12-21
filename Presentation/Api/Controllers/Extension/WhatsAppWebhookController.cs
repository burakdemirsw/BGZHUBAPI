using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.WhatsApp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Api.Controllers.Extension;

/// <summary>
/// Meta'nın WhatsApp bildirimleri (webhook): <c>api/integrations/whatsapp/webhook</c>. Adres bütün firmalarda ortaktır ve Meta
/// panelindeki uygulamanın WhatsApp → Configuration bölümüne bir kez yazılır; mesajın firması bildirimdeki numara kimliğinden
/// bulunur. Giriş istemez: GET'te doğrulama anahtarı, POST'ta gövdenin imzası (X-Hub-Signature-256) Instagram'ınkiyle aynı
/// ayarlardan (appsettings → Instagram, boşsa dbo.InstagramAppSettings) doğrulanır.
/// Uçlar <c>[AllowAnonymous]</c> ile tek tek işaretlenir (bkz. IntegrationWebhooksController).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/integrations/whatsapp")]
public class WhatsAppWebhookController(IWhatsAppWebhookService webhookService, ILogger<WhatsAppWebhookController> logger) : ControllerBase
{
    /// <summary>Meta'nın tek bildiriminde beklenen en büyük gövde.</summary>
    private const int MaxBodyLength = 1024 * 1024;

    /// <summary>Meta panelinde webhook adresi kaydedilirken yapılan doğrulama: anahtar tutarsa hub.challenge aynen döner.</summary>
    [AllowAnonymous]
    [HttpGet("webhook")]
    public async Task<IActionResult> VerifyAsync(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge,
        CancellationToken cancellationToken)
    {
        if (mode != "subscribe" || string.IsNullOrEmpty(challenge) || !await webhookService.IsVerifyTokenValidAsync(verifyToken, cancellationToken))
        {
            logger.LogWarning("WhatsApp webhook doğrulaması reddedildi. Mode={Mode}", mode);
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        return Content(challenge, "text/plain");
    }

    /// <summary>
    /// Mesaj ve durum bildirimi. İmza tutmazsa 401; işlenemezse 500 döner ve Meta bildirimi yeniden gönderir (aynı mesaj ikinci kez
    /// yazılmaz). Tanınmayan numara ya da olay 200 ile atlanır.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> ReceiveAsync(CancellationToken cancellationToken)
    {
        if (Request.ContentLength > MaxBodyLength)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        var body = buffer.ToArray();

        if (!await webhookService.IsSignatureValidAsync(body, Request.Headers["X-Hub-Signature-256"], cancellationToken))
        {
            logger.LogWarning("WhatsApp webhook imzası tutmadı; appsettings → Instagram:AppSecrets / dbo.InstagramAppSettings kontrol edilmeli.");
            return Unauthorized();
        }

        await webhookService.ReceiveAsync(body, cancellationToken);
        return Ok();
    }
}
