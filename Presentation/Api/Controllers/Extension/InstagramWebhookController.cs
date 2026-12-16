using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Services.Instagram;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Api.Controllers.Extension;

/// <summary>
/// Meta'nın Instagram bildirimleri (webhook): <c>api/integrations/instagram/webhook</c>. Adres bütün firmalarda ortaktır ve
/// Meta panelindeki uygulamaya bir kez yazılır; mesajın firması bildirimdeki hesap kimliğinden bulunur. Giriş istemez:
/// GET'te doğrulama anahtarı, POST'ta gövdenin imzası (X-Hub-Signature-256) appsettings → Instagram ile (boşsa
/// dbo.InstagramAppSettings) doğrulanır.
/// Uçlar <c>[AllowAnonymous]</c> ile tek tek işaretlenir (bkz. IntegrationWebhooksController).
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/integrations/instagram")]
public class InstagramWebhookController(IInstagramWebhookService webhookService, ILogger<InstagramWebhookController> logger) : ControllerBase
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
            logger.LogWarning("Instagram webhook doğrulaması reddedildi. Mode={Mode}", mode);
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        return Content(challenge, "text/plain");
    }

    /// <summary>
    /// Mesaj bildirimi. İmza tutmazsa 401; işlenemezse 500 döner ve Meta bildirimi yeniden gönderir (aynı mesaj ikinci kez
    /// yazılmaz). Tanınmayan hesap ya da olay 200 ile atlanır.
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
            logger.LogWarning("Instagram webhook imzası tutmadı; appsettings → Instagram:AppSecrets / dbo.InstagramAppSettings kontrol edilmeli.");
            return Unauthorized();
        }

        await webhookService.ReceiveAsync(body, cancellationToken);
        return Ok();
    }
}
