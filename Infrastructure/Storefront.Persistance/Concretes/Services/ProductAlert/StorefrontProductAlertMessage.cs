using System;
using System.Net;
using System.Text;

namespace Storefront.Persistance.Concretes.Services.ProductAlert;

/// <summary>
/// Bir ürün haberinin iki biçimi: SMS metni ve e-postası. Kayıt hangi yoldansa (numara ya da adres) o gider
/// (<see cref="StorefrontProductAlertDispatcher{TAlert}"/>).
/// </summary>
/// <param name="SmsText">"ornek.com: Beklediğiniz ... yeniden stokta. https://..."</param>
/// <param name="Mail">E-postanın konusu ve gövdesi.</param>
public sealed record StorefrontProductAlertMessage(string SmsText, StorefrontProductAlertMail Mail);

/// <summary>
/// Ziyaretçiye giden haber e-postası. Mağazanın müşterisine gider: platformun adı ya da biçimi yazılmaz, gönderen adı sitenin adıdır
/// (<see cref="SiteName"/>). Gövde sade HTML'dir; bütün metinler kodlanır, bağlantı yalnız http(s) ise yazılır.
/// </summary>
/// <param name="SiteName">"ornek.com"; gönderen adı ve imza.</param>
/// <param name="Subject">"ornek.com: Beklediğiniz ürün yeniden stokta"</param>
/// <param name="Heading">Büyük başlık.</param>
/// <param name="ProductName">Ürünün adı.</param>
/// <param name="Detail">Ürünün altındaki satır: beklenen seçenekler ya da yeni fiyat; yoksa null.</param>
/// <param name="ImageUrl">Ürünün görseli; yoksa null.</param>
/// <param name="ProductUrl">Düğmenin açtığı ürün sayfası; yoksa düğme yazılmaz.</param>
public sealed record StorefrontProductAlertMail(
    string SiteName,
    string Subject,
    string Heading,
    string ProductName,
    string? Detail,
    string? ImageUrl,
    string? ProductUrl)
{
    /// <summary>Gönderen adında yazılmayacak karakterler (başlığı bozar).</summary>
    private static readonly char[] HeaderBreakers = ['\r', '\n', '"', '<', '>'];

    /// <summary>Gönderen adı: sitenin adı, başlığı bozacak karakterler atılır.</summary>
    public string SenderName
    {
        get
        {
            var name = string.Join(' ', SiteName.Split(HeaderBreakers, StringSplitOptions.RemoveEmptyEntries)).Trim();
            return name.Length == 0 ? "Ürün haberi" : name;
        }
    }

    /// <summary>E-postanın gövdesi.</summary>
    public string ToHtml()
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.Append("<title>").Append(Encode(Subject)).Append("</title></head>");
        html.Append("<body style=\"margin:0;padding:0;background:#f4f5f7;font-family:Arial,Helvetica,sans-serif;color:#1f2937;\">");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background:#f4f5f7;padding:24px 12px;\"><tr><td align=\"center\">");
        html.Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:520px;background:#ffffff;border:1px solid #e5e7eb;border-radius:12px;\">");

        html.Append("<tr><td style=\"padding:24px 24px 8px;font-size:13px;color:#6b7280;\">").Append(Encode(SenderName)).Append("</td></tr>");
        html.Append("<tr><td style=\"padding:0 24px 16px;font-size:20px;font-weight:bold;line-height:1.3;\">").Append(Encode(Heading)).Append("</td></tr>");

        var image = SafeUrl(ImageUrl);
        if (image is not null)
        {
            html.Append("<tr><td style=\"padding:0 24px 16px;\" align=\"center\"><img src=\"").Append(Encode(image))
                .Append("\" alt=\"").Append(Encode(ProductName))
                .Append("\" width=\"240\" style=\"display:block;max-width:100%;height:auto;border-radius:8px;border:0;\"></td></tr>");
        }

        html.Append("<tr><td style=\"padding:0 24px;font-size:16px;font-weight:bold;line-height:1.4;\">").Append(Encode(ProductName)).Append("</td></tr>");
        if (!string.IsNullOrWhiteSpace(Detail))
            html.Append("<tr><td style=\"padding:4px 24px 0;font-size:14px;color:#4b5563;line-height:1.4;\">").Append(Encode(Detail)).Append("</td></tr>");

        var url = SafeUrl(ProductUrl);
        if (url is not null)
        {
            html.Append("<tr><td style=\"padding:20px 24px 8px;\"><a href=\"").Append(Encode(url))
                .Append("\" style=\"display:inline-block;background:#111827;color:#ffffff;text-decoration:none;font-weight:bold;font-size:15px;padding:12px 22px;border-radius:8px;\">Ürüne git</a></td></tr>");
        }

        html.Append("<tr><td style=\"padding:20px 24px 24px;font-size:12px;color:#9ca3af;line-height:1.5;\">")
            .Append("Bu e-postayı ").Append(Encode(SenderName))
            .Append(" sitesindeki sohbette bu ürün için haber istediğiniz için aldınız. Tek seferlik bir bildirimdir; yeniden gönderilmez.")
            .Append("</td></tr>");

        html.Append("</table></td></tr></table></body></html>");
        return html.ToString();
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    /// <summary>Yalnız http(s) adres yazılır.</summary>
    private static string? SafeUrl(string? value)
        => Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.AbsoluteUri
            : null;
}
