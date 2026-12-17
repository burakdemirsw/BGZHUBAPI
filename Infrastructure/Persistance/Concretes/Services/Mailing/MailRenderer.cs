#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Application.DTOs.Billing;
using Application.DTOs.Common;
using Application.DTOs.Mailing;
using Domain.Entities;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Mailing
{
    /// <summary>
    /// Düz yazıyı mail HTML'ine çevirir. Metin ve alan değerleri HTML'den arındırılır; yalnız şu işaretler biçime döner:
    /// boş satır = yeni paragraf, "- " = madde, "| Ad | Değer" = bilgi tablosu, **kalın**, [yazı](https://adres). Alanı boş
    /// kalan bilgi satırı yazılmaz (örn. denemesi olmayan üyede deneme bitişi).
    /// </summary>
    internal sealed partial class MailRenderer(
        IOptions<MailingOptions> mailingOptions, IOptions<ClientAppSettings> clientAppSettings)
    {
        private const string Font = "font-family:'Segoe UI',Roboto,Helvetica,Arial,sans-serif;";
        private const string TitleColor = "#0f172a";
        private const string TextColor = "#334155";
        private const string MutedColor = "#64748b";
        private const string LineColor = "#e2e8f0";
        private const string Accent = "#0b6bcb";

        [GeneratedRegex(@"\{\{\s*(\w+)\s*\}\}")]
        private static partial Regex VariablePattern();

        [GeneratedRegex(@"\*\*(.+?)\*\*")]
        private static partial Regex BoldPattern();

        [GeneratedRegex(@"\[([^\[\]\n]+)\]\((https?://[^\s()]+)\)")]
        private static partial Regex LinkPattern();

        /// <summary>Metinde geçen {{…}} alanlarının adları.</summary>
        public static IEnumerable<string> VariablesOf(IMailContent content) =>
            new[] { content.Subject, content.Heading, content.Body, content.ButtonText }
                .SelectMany(text => VariablePattern().Matches(text ?? string.Empty))
                .Select(match => match.Groups[1].Value)
                .Distinct();

        /// <summary>Konu satırı: alanlar doldurulur, satır sonu atılır (mail başlığına satır eklenemez).</summary>
        public static string RenderSubject(IMailContent content, IReadOnlyDictionary<string, string> values) =>
            VariablePattern().Replace(content.Subject, match => values.GetValueOrDefault(match.Groups[1].Value, string.Empty))
                .ReplaceLineEndings(" ").Trim();

        /// <param name="unsubscribeUrl">Duyuru ve tanıtım mailinde listeden çıkma adresi; hesap mailinde null.</param>
        public string RenderHtml(IMailContent content, string category, IReadOnlyDictionary<string, string> values, string? unsubscribeUrl)
        {
            var html = new StringBuilder()
                .Append("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"UTF-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">")
                .Append($"<title>{WebUtility.HtmlEncode(RenderSubject(content, values))}</title></head>")
                .Append($"<body style=\"margin:0;padding:0;background-color:#f4f6f9;{Font}\">")
                .Append("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"background-color:#f4f6f9;\"><tr><td align=\"center\" style=\"padding:32px 12px;\">")
                .Append($"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"max-width:560px;background-color:#ffffff;border:1px solid {LineColor};border-top:4px solid {Accent};border-radius:10px;text-align:left;\">")
                .Append($"<tr><td style=\"padding:20px 32px;border-bottom:1px solid {LineColor};color:{TitleColor};font-size:18px;font-weight:700;\">BGZHUB</td></tr>");

            if (!string.IsNullOrWhiteSpace(content.ImageUrl))
                html.Append($"<tr><td><img src=\"{WebUtility.HtmlEncode(content.ImageUrl)}\" alt=\"\" width=\"560\" style=\"display:block;width:100%;height:auto;border:0;\"></td></tr>");

            html.Append($"<tr><td style=\"padding:28px 32px 32px;\"><h1 style=\"margin:0 0 16px;color:{TitleColor};font-size:22px;line-height:1.35;font-weight:600;\">{Inline(content.Heading, values)}</h1>");
            AppendBody(html, content.Body ?? string.Empty, values);
            AppendButton(html, content, values);
            html.Append($"</td></tr><tr><td style=\"padding:18px 32px 22px;border-top:1px solid {LineColor};color:{MutedColor};font-size:12px;line-height:1.6;\">");
            AppendFooter(html, category, unsubscribeUrl);
            return html.Append("</td></tr></table></td></tr></table></body></html>").ToString();
        }

        /// <summary>Panel adresi ("/subscription") tam adrese çevrilir; tam adres olduğu gibi döner.</summary>
        public string ToAbsoluteUrl(string url)
        {
            if (!url.StartsWith('/'))
                return url;

            var panelUrl = mailingOptions.Value.PanelUrl;
            return string.IsNullOrWhiteSpace(panelUrl) ? clientAppSettings.Value.BuildUrl(url) : $"{panelUrl.TrimEnd('/')}{url}";
        }

        private static void AppendBody(StringBuilder html, string body, IReadOnlyDictionary<string, string> values)
        {
            var block = new List<string>();
            var blockKind = LineKind.Text;

            void Flush()
            {
                if (block.Count > 0)
                    AppendBlock(html, blockKind, block);
                block.Clear();
            }

            foreach (var line in body.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()))
            {
                if (line.Length == 0)
                {
                    Flush();
                    continue;
                }

                var kind = line.StartsWith("- ", StringComparison.Ordinal) ? LineKind.Bullet : line.StartsWith('|') ? LineKind.Row : LineKind.Text;
                if (kind == LineKind.Row && IsEmptyRow(line, values))
                    continue;
                if (kind != blockKind)
                    Flush();
                blockKind = kind;
                block.Add(kind switch
                {
                    LineKind.Bullet => $"<li style=\"margin:0 0 6px;\">{Inline(line[2..], values)}</li>",
                    LineKind.Row => RenderRow(line, values),
                    _ => Inline(line, values)
                });
            }
            Flush();
        }

        private enum LineKind { Text, Bullet, Row }

        private static void AppendBlock(StringBuilder html, LineKind kind, List<string> lines)
        {
            const string textStyle = $"color:{TextColor};font-size:15px;line-height:1.65;";
            html.Append(kind switch
            {
                LineKind.Bullet => $"<ul style=\"margin:0 0 16px;padding-left:22px;{textStyle}\">{string.Concat(lines)}</ul>",
                LineKind.Row => "<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:0 0 20px;background-color:#f7f7f9;border-radius:8px;\"><tr><td style=\"padding:12px 18px;\">"
                    + $"<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" cellspacing=\"0\">{string.Concat(lines)}</table></td></tr></table>",
                _ => $"<p style=\"margin:0 0 16px;{textStyle}\">{string.Join("<br>", lines)}</p>"
            });
        }

        private static string[] CellsOf(string line) => line.Trim('|').Split('|', 2);

        /// <summary>Değeri {{…}} alanından gelen ve bu mailde boş kalan satır.</summary>
        private static bool IsEmptyRow(string line, IReadOnlyDictionary<string, string> values) =>
            CellsOf(line) is [_, var value] && VariablePattern().IsMatch(value) && string.IsNullOrWhiteSpace(Inline(value, values));

        private static string RenderRow(string line, IReadOnlyDictionary<string, string> values)
        {
            var cells = CellsOf(line);
            return $"<tr><td style=\"padding:5px 12px 5px 0;color:{MutedColor};font-size:13px;width:40%;vertical-align:top;\">{Inline(cells[0].Trim(), values)}</td>"
                + $"<td style=\"padding:5px 0;color:{TitleColor};font-size:14px;font-weight:600;vertical-align:top;\">{Inline(cells.Length > 1 ? cells[1].Trim() : string.Empty, values)}</td></tr>";
        }

        private void AppendButton(StringBuilder html, IMailContent content, IReadOnlyDictionary<string, string> values)
        {
            if (string.IsNullOrWhiteSpace(content.ButtonText) || string.IsNullOrWhiteSpace(content.ButtonUrl))
                return;

            html.Append($"<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" style=\"margin:8px 0 0;\"><tr><td style=\"background-color:{Accent};border-radius:8px;\">")
                .Append($"<a href=\"{WebUtility.HtmlEncode(ToAbsoluteUrl(content.ButtonUrl))}\" target=\"_blank\" style=\"display:inline-block;padding:12px 26px;color:#ffffff;font-size:15px;font-weight:600;text-decoration:none;\">")
                .Append(Inline(content.ButtonText, values)).Append("</a></td></tr></table>");
        }

        private void AppendFooter(StringBuilder html, string category, string? unsubscribeUrl)
        {
            html.Append(MailCategories.CanUnsubscribe(category)
                ? "Bu e-postayı BGZHUB kullanıcısı olduğunuz için aldınız."
                : "Bu e-posta BGZHUB hesabınızla ilgili olduğu için gönderildi.");
            if (!string.IsNullOrWhiteSpace(mailingOptions.Value.SenderInfo))
                html.Append($"<br>{WebUtility.HtmlEncode(mailingOptions.Value.SenderInfo)}");
            if (unsubscribeUrl is not null)
                html.Append($"<br><a href=\"{WebUtility.HtmlEncode(unsubscribeUrl)}\" target=\"_blank\" style=\"color:{MutedColor};text-decoration:underline;\">Duyuru ve tanıtım e-postalarını almak istemiyorum</a>");
        }

        // Değerler işaretler çevrildikten sonra yazılır: şirket adındaki ** ya da [..](..) biçime dönmez. Değerdeki satır sonu
        // korunur (ör. bildirimdeki ürün listesi)
        private static string Inline(string? text, IReadOnlyDictionary<string, string> values)
        {
            var encoded = WebUtility.HtmlEncode(text ?? string.Empty);
            encoded = LinkPattern().Replace(encoded, $"<a href=\"$2\" target=\"_blank\" style=\"color:{Accent};\">$1</a>");
            encoded = BoldPattern().Replace(encoded, "<strong>$1</strong>");
            return VariablePattern().Replace(encoded, match =>
                WebUtility.HtmlEncode(values.GetValueOrDefault(match.Groups[1].Value, string.Empty)).ReplaceLineEndings("<br>"));
        }
    }
}
