using System.Collections.Generic;
using System.Linq;
using Application.DTOs.Billing;
using Application.DTOs.PushNotification;
using Application.Services;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Rules;

namespace SmartAlerts.Persistance.Concretes.Services.Check;

/// <summary>
/// Akıllı Uyarılar'ın bildirim tipleri: her uyarı durumu ayrı tiptir. Kapatılan tipin uyarısı listede yine görünür, yalnız
/// telefona gelmez.
/// </summary>
public sealed class SmartAlertPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => AppCodes.SmartAlerts;

    public string AppName => "Akıllı Uyarılar";

    public int SortOrder => 35;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } = SmartAlertRuleCatalog.All
        .Select((rule, index) => new PushNotificationTypeDefinition(
            SmartAlertPushTypes.CodeOf(rule.Code),
            rule.Name,
            $"{rule.Description} {SettingsHint(rule)}",
            SmartAlertPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: index + 1))
        .ToList();

    /// <summary>Uyarının neyinin Uyarı Ayarları'nda değiştiği.</summary>
    private static string SettingsHint(SmartAlertRuleDefinition rule)
        => rule.CustomerList is { } list && rule.Parameters.Count == 0
            ? $"{list.Label} Uyarı Ayarları sayfasından düzenlenir."
            : "Sınırları Uyarı Ayarları sayfasından değişir.";
}
