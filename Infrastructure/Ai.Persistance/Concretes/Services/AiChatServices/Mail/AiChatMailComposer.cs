#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Mail;

/// <param name="Body">Cevabın ya da AI'nın yazdığı mailin metni, sohbetteki biçimiyle.</param>
/// <param name="SenderName">Gönderen kullanıcının adı.</param>
/// <param name="Note">Kullanıcının mailin başına yazdığı not.</param>
/// <param name="Question">Gönderilen cevabın sorusu; AI'nın yazdığı mailde null.</param>
/// <param name="AttachmentText">Ekte ne olduğu; ek yoksa null.</param>
internal sealed record AiChatMailContent(string Body, string SenderName, string? Note = null, string? Question = null, string? AttachmentText = null);

/// <summary>
/// AI Sohbet mailinin gövdesi. Sohbetteki biçim (# başlık, - / 1. madde, | tablo |, **kalın**, `kod`, [ad](adres)) mail
/// HTML'ine çevrilir; mail programları sayfa stilini okumadığı için biçim satır içidir. Bütün metin önce kaçışlanır,
/// bağlantı yalnız http / https adresine verilir. Cevaptaki [1] gibi kaynak işaretleri atılır.
/// </summary>
internal static partial class AiChatMailComposer
{
    private const string MutedColor = "#6b7280";
    private const string BorderColor = "#dfe3e8";
    private const string CellStyle = "border:1px solid " + BorderColor + ";padding:6px 10px;text-align:left;vertical-align:top;";
    private const int MaxQuestionLength = 1000;

    internal static string Compose(AiChatMailContent content)
    {
        var html = new StringBuilder();
        html.Append("<div style=\"font-family:Segoe UI,Arial,sans-serif;font-size:14px;line-height:1.5;color:#2b2f33;\">");

        if (!string.IsNullOrWhiteSpace(content.Note))
            html.Append($"<p style=\"margin:0 0 14px;white-space:pre-line;\">{Encode(content.Note.Trim())}</p>");

        if (!string.IsNullOrWhiteSpace(content.Question))
            html.Append($"<p style=\"margin:0 0 14px;padding:8px 12px;border-left:3px solid {BorderColor};color:{MutedColor};white-space:pre-line;\">")
                .Append($"<strong>Soru:</strong> {Encode(Shorten(content.Question.Trim(), MaxQuestionLength))}</p>");

        AppendBody(html, content.Body);

        if (content.AttachmentText is { } attachmentText)
            html.Append($"<p style=\"margin:14px 0 0;color:{MutedColor};\">{Encode(attachmentText)}</p>");

        html.Append($"<p style=\"margin:20px 0 0;color:{MutedColor};font-size:12px;\">{Encode(DescribeSender(content.SenderName))}</p></div>");
        return html.ToString();
    }

    private static string DescribeSender(string senderName)
    {
        var sender = string.IsNullOrWhiteSpace(senderName) ? "bir BGZHUB kullanıcısı" : senderName;
        return $"Bu mail {sender} tarafından BGZHUB AI Sohbet'ten gönderildi. Yanıtınız doğrudan gönderene gider.";
    }

    /// <summary>Sohbet metnini satır satır HTML'e çevirir: paragraf, başlık, madde listesi, tablo, ayraç.</summary>
    private static void AppendBody(StringBuilder html, string? text)
    {
        var paragraph = new List<string>();
        var table = new List<string>();
        string? listTag = null;

        foreach (var rawLine in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith('|'))
            {
                FlushParagraph();
                CloseList();
                table.Add(line);
                continue;
            }

            FlushTable();
            if (line.Length == 0)
            {
                FlushParagraph();
                CloseList();
            }
            else if (HeadingPattern().Match(line) is { Success: true } heading)
            {
                FlushParagraph();
                CloseList();
                html.Append($"<p style=\"margin:16px 0 6px;font-size:15px;font-weight:600;\">{Inline(heading.Groups[1].Value)}</p>");
            }
            else if (BulletPattern().Match(line) is { Success: true } bullet)
            {
                FlushParagraph();
                OpenList("ul");
                html.Append($"<li style=\"margin:0 0 4px;\">{Inline(bullet.Groups[1].Value)}</li>");
            }
            else if (NumberedPattern().Match(line) is { Success: true } numbered)
            {
                FlushParagraph();
                OpenList("ol");
                html.Append($"<li style=\"margin:0 0 4px;\">{Inline(numbered.Groups[1].Value)}</li>");
            }
            else if (RulePattern().IsMatch(line))
            {
                FlushParagraph();
                CloseList();
                html.Append($"<hr style=\"border:0;border-top:1px solid {BorderColor};margin:14px 0;\">");
            }
            else
            {
                CloseList();
                paragraph.Add(Inline(line));
            }
        }

        FlushTable();
        FlushParagraph();
        CloseList();

        void FlushParagraph()
        {
            if (paragraph.Count == 0)
                return;
            html.Append($"<p style=\"margin:0 0 12px;\">{string.Join("<br>", paragraph)}</p>");
            paragraph.Clear();
        }

        void OpenList(string tag)
        {
            if (listTag == tag)
                return;
            CloseList();
            html.Append($"<{tag} style=\"margin:0 0 12px;padding-left:22px;\">");
            listTag = tag;
        }

        void CloseList()
        {
            if (listTag is null)
                return;
            html.Append($"</{listTag}>");
            listTag = null;
        }

        void FlushTable()
        {
            if (table.Count == 0)
                return;
            AppendTable(html, table);
            table.Clear();
        }
    }

    /// <summary>| ile yazılmış tablo; ilk satır başlıktır, |---| ayraç satırı atılır.</summary>
    private static void AppendTable(StringBuilder html, List<string> lines)
    {
        var rows = lines
            .Where(line => !TableSeparatorPattern().IsMatch(line))
            .Select(line => line.Trim('|').Split('|').Select(cell => cell.Trim()).ToList())
            .ToList();
        if (rows.Count == 0)
            return;

        html.Append("<div style=\"overflow-x:auto;margin:0 0 12px;\"><table style=\"border-collapse:collapse;font-size:13px;\">");
        for (var index = 0; index < rows.Count; index++)
        {
            var isHeader = index == 0 && rows.Count > 1;
            html.Append("<tr>");
            foreach (var cell in rows[index])
            {
                html.Append(isHeader
                    ? $"<th style=\"{CellStyle}background:#f3f5f7;\">{Inline(cell)}</th>"
                    : $"<td style=\"{CellStyle}\">{Inline(cell)}</td>");
            }
            html.Append("</tr>");
        }
        html.Append("</table></div>");
    }

    /// <summary>Satır içi biçim; metin önce kaçışlanır, biçim kaçışlanmış metne uygulanır.</summary>
    private static string Inline(string text)
    {
        var encoded = Encode(SourceMarkerPattern().Replace(text, string.Empty));
        encoded = LinkPattern().Replace(encoded, match => $"<a href=\"{match.Groups[2].Value}\" style=\"color:#0b6bcb;\">{match.Groups[1].Value}</a>");
        encoded = BoldPattern().Replace(encoded, "<strong>$1</strong>");
        return CodePattern().Replace(encoded, "<code style=\"font-family:Consolas,monospace;background:#f3f5f7;padding:0 4px;\">$1</code>");
    }

    private static string Shorten(string text, int maxLength) => text.Length <= maxLength ? text : $"{text[..maxLength].TrimEnd()}…";

    private static string Encode(string text) => WebUtility.HtmlEncode(text);

    [GeneratedRegex(@"^#{1,6}\s+(.+)$")]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"^[-*•]\s+(.+)$")]
    private static partial Regex BulletPattern();

    [GeneratedRegex(@"^\d{1,3}[.)]\s+(.+)$")]
    private static partial Regex NumberedPattern();

    [GeneratedRegex(@"^(?:-{3,}|\*{3,}|_{3,})$")]
    private static partial Regex RulePattern();

    [GeneratedRegex(@"^\|[\s:|-]*-[\s:|-]*$")]
    private static partial Regex TableSeparatorPattern();

    // Kaynak işareti: [1], bağlantı değil ([1](adres) bağlantıdır)
    [GeneratedRegex(@"\s?\[\d{1,3}\](?!\()")]
    private static partial Regex SourceMarkerPattern();

    [GeneratedRegex(@"\[([^\]]+)\]\((https?://[^\s)]+)\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex BoldPattern();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex CodePattern();
}
