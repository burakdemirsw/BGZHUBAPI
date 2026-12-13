using System;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Storefront.Application.DTOs.Order;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Services;

namespace Api.Controllers.Storefront;

/// <summary>
/// Sohbette kartla ödemenin dışarıdan çağrılan uçları: PayTR'nin bildirimi ve ödemeden dönüş sayfası. Bildirim adresi bütün
/// mağazalar için aynıdır; mağaza, ödeme kaydından bulunur ve imza o mağazanın anahtarıyla doğrulanır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("storefront-payment")]
public class StorefrontPaymentController(IStorefrontPaymentResultService paymentResultService) : ControllerBase
{
    /// <summary>
    /// PayTR'nin sunucusundan gelen ödeme sonucu. "OK" dışındaki her cevapta PayTR bildirimi yeniden gönderir. Bu sisteme ait
    /// olmayan ödemeye "OK" denmez: adres mağazanın kendi sitesinin ödemeleri için de yazılmışsa mağaza bunu PayTR panelinde
    /// "Devam Ediyor" olarak görür.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("paytr-callback")]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> PayTrCallback([FromForm] IFormCollection form)
    {
        var isHandled = await paymentResultService.HandleCallbackAsync(new PayTrCallback(
            form["merchant_oid"].ToString(),
            form["status"].ToString(),
            form["total_amount"].ToString(),
            form["hash"].ToString(),
            form["test_mode"].ToString(),
            form["failed_reason_msg"].ToString(),
            form["failed_reason_code"].ToString()));
        return isHandled ? Content("OK", "text/plain") : BadRequest();
    }

    /// <summary>
    /// Müşterinin ödeme formundan döndüğü sayfa. Sohbetteki pencerede açıldıysa widget'a haber verir, ayrı sekmede açıldıysa
    /// mağazanın sitesine döndürür. Siparişi bu sayfa değil PayTR'nin bildirimi onaylar.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("return/{paymentId:guid}")]
    [HttpPost("return/{paymentId:guid}")]
    [EnableRateLimiting(StorefrontChatController.RateLimitPolicyName)]
    public async Task<IActionResult> Return(Guid paymentId)
    {
        var result = await paymentResultService.GetReturnAsync(paymentId);
        if (result is null)
            return NotFound();

        Response.Headers.CacheControl = "no-store";
        return Content(BuildReturnPage(result), "text/html; charset=utf-8");
    }

    private static string BuildReturnPage(StorefrontPaymentReturn result)
    {
        var (title, text) = result.Status switch
        {
            StorefrontCardPaymentStatuses.Paid => ("Ödemeniz alındı", "Sipariş bilginiz sohbette."),
            StorefrontCardPaymentStatuses.Failed => ("Ödeme tamamlanmadı", "Sohbetten yeniden deneyebilir ya da başka bir ödeme yöntemi seçebilirsiniz."),
            _ => ("Ödemeniz kontrol ediliyor", "Sonuç birazdan sohbette görünecek."),
        };
        var site = result.ReturnUrl;
        var link = site is null ? string.Empty : $"<p><a href=\"{HtmlEncoder.Default.Encode(site)}\" target=\"_top\">Siteye dön</a></p>";
        // JavaScriptEncoder "<", ">" ve tırnakları kaçırır; adres betiğin dışına taşamaz.
        var siteScript = JavaScriptEncoder.Default.Encode(site ?? string.Empty);
        var status = JavaScriptEncoder.Default.Encode(result.Status);

        return $$"""
            <!DOCTYPE html>
            <html lang="tr">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex">
            <title>{{title}}</title>
            <style>
            body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;font-family:system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;background:#f7f7f9;color:#1f2933;text-align:center}
            main{padding:24px;max-width:360px}
            h1{font-size:20px;margin:0 0 8px}
            p{font-size:15px;line-height:1.5;margin:0 0 16px;color:#52606d}
            a{color:#0b6bcb}
            </style>
            </head>
            <body>
            <main><h1>{{title}}</h1><p>{{text}}</p>{{link}}</main>
            <script>
            (function () {
              var site = "{{siteScript}}";
              if (!site) return;
              if (window.parent !== window) {
                window.parent.postMessage({ source: "bgzhub-payment", status: "{{status}}" }, site);
              } else {
                setTimeout(function () { window.location.replace(site); }, 3000);
              }
            })();
            </script>
            </body>
            </html>
            """;
    }
}
