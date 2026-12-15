using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>Bir otomasyonun aynı anda bulduğu uyarıların tek telefon bildirimindeki metni; başlık otomasyonun adıdır.</summary>
internal static class SmartAlertNotificationTexts
{
    /// <summary>Çoklu bildirimde adı yazılan en fazla konu.</summary>
    private const int MaxNames = 2;

    /// <summary>Telefonda kesilmeden okunan konu adı uzunluğu.</summary>
    private const int MaxNameLength = 60;

    /// <param name="countText">Çok konulu bildirimde sayının arkasına yazılan metin ("3 ürünün stoğu azaldı").</param>
    public static SmartAlertNotificationText Build(string title, string countText, IReadOnlyList<SmartAlertFinding> findings)
    {
        if (findings.Count == 1)
        {
            var finding = findings[0];
            return new SmartAlertNotificationText(title, $"{SmartAlertText.Shorten(finding.Title, MaxNameLength)}: {finding.Detail}");
        }

        var names = string.Join(", ", findings.Take(MaxNames).Select(f => SmartAlertText.Shorten(f.Title, MaxNameLength)));
        var rest = findings.Count - MaxNames;
        var list = rest > 0 ? $"{names} ve {SmartAlertText.Count(rest)} tane daha" : names;
        return new SmartAlertNotificationText(title, $"{SmartAlertText.Count(findings.Count)} {countText}: {list}. Ayrıntılar listede.");
    }
}
