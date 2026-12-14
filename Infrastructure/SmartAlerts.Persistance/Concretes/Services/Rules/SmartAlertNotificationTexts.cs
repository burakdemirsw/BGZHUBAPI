using System;
using System.Collections.Generic;
using System.Linq;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Common;

namespace SmartAlerts.Persistance.Concretes.Services.Rules;

/// <summary>Aynı turda yakalanan durumların tek bildirimdeki metni.</summary>
internal static class SmartAlertNotificationTexts
{
    /// <summary>Çoklu bildirimde adı yazılan en fazla konu.</summary>
    private const int MaxNames = 2;

    /// <summary>Telefonda kesilmeden okunan ürün adı uzunluğu.</summary>
    private const int MaxNameLength = 60;

    /// <param name="single">Tek konuluk bildirimin başlığı.</param>
    /// <param name="multiple">Çok konuluk bildirimin başlığı; sayı başına yazılır ("3 çok satan ürün tükendi").</param>
    public static SmartAlertNotificationText Build(IReadOnlyList<SmartAlertFinding> findings, string single, string multiple)
    {
        if (findings.Count == 1)
        {
            var finding = findings[0];
            return new SmartAlertNotificationText(single, $"{SmartAlertText.Shorten(finding.Title, MaxNameLength)}: {finding.Detail}");
        }

        var names = string.Join(", ", findings.Take(MaxNames).Select(f => SmartAlertText.Shorten(f.Title, MaxNameLength)));
        var rest = findings.Count - MaxNames;
        return new SmartAlertNotificationText(
            $"{SmartAlertText.Count(findings.Count)} {multiple}",
            rest > 0 ? $"{names} ve {SmartAlertText.Count(rest)} tane daha. Ayrıntılar listede." : $"{names}. Ayrıntılar listede.");
    }
}
