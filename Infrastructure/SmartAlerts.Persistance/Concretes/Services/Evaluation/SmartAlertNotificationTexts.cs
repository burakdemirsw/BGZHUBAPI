using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>Bir otomasyonun aynı anda bulduğu uyarıların tek bildirimdeki (telefon ve mail) metni; başlık otomasyonun adıdır.</summary>
internal static class SmartAlertNotificationTexts
{
    /// <summary>Çoklu bildirimde adı yazılan en fazla konu.</summary>
    private const int MaxNames = 2;

    /// <summary>Telefonda kesilmeden okunan konu adı uzunluğu.</summary>
    private const int MaxNameLength = 60;

    /// <summary>Mailde satır satır yazılan en fazla konu (ürün listesi yeniden okununca yüzlerce konu birlikte bulunabilir).</summary>
    private const int MaxMailLines = 50;

    /// <param name="countText">Çok konulu bildirimde sayının arkasına yazılan metin ("3 ürünün stoğu azaldı").</param>
    public static SmartAlertNotificationText Build(string title, string countText, IReadOnlyList<SmartAlertFinding> findings)
    {
        if (findings.Count == 1)
        {
            var finding = findings[0];
            return new SmartAlertNotificationText(title, $"{SmartAlertText.Shorten(finding.Title, MaxNameLength)}: {finding.Detail}", MailLine(finding));
        }

        var names = string.Join(", ", findings.Take(MaxNames).Select(f => SmartAlertText.Shorten(f.Title, MaxNameLength)));
        var rest = findings.Count - MaxNames;
        var list = rest > 0 ? $"{names} ve {SmartAlertText.Count(rest)} tane daha" : names;
        var count = $"{SmartAlertText.Count(findings.Count)} {countText}";
        return new SmartAlertNotificationText(title, $"{count}: {list}. Ayrıntılar listede.", MailBody(count, findings));
    }

    private static string MailBody(string count, IReadOnlyList<SmartAlertFinding> findings)
    {
        var lines = findings.Take(MaxMailLines).Select(MailLine).Prepend($"{count}:").ToList();
        if (findings.Count > MaxMailLines)
            lines.Add($"ve {SmartAlertText.Count(findings.Count - MaxMailLines)} tane daha; tamamı listede.");
        return string.Join('\n', lines);
    }

    private static string MailLine(SmartAlertFinding finding) => $"{finding.Title}: {finding.Detail}";
}
