using System.Collections.Generic;
using System.Linq;
using Application.DTOs.Billing;
using Application.DTOs.PushNotification;
using Application.Services;
using SmartAlerts.Application.DTOs;
using SmartAlerts.Persistance.Concretes.Services.Triggers;

namespace SmartAlerts.Persistance.Concretes.Services.Evaluation;

/// <summary>
/// Akıllı Uyarılar'ın bildirim tipleri: her olay ayrı tiptir, aynı olaydan kurulan otomasyonlar aynı tipi kullanır. Kapatılan
/// tipin uyarısı listede yine görünür, yalnız telefona gelmez. Her olay mail ve SMS olarak da alınabilir (varsayılan kapalı; SMS
/// Ayarlar → Bildirimler'de seçilen SMS terminaliyle gider).
/// </summary>
public sealed class SmartAlertPushNotificationTypeProvider : IPushNotificationTypeProvider
{
    public string AppCode => AppCodes.SmartAlerts;

    public string AppName => "Otomasyonlar";

    public int SortOrder => 35;

    public IReadOnlyList<PushNotificationTypeDefinition> Types { get; } = SmartAlertTriggerCatalog.All
        .Select((trigger, index) => new PushNotificationTypeDefinition(
            SmartAlertPushTypes.CodeOf(trigger.Definition.Code),
            trigger.Definition.Name,
            $"{trigger.Definition.Description} Yalnız bu olayla kurduğunuz otomasyonlar için gelir.",
            SmartAlertPushTypes.MenuUrl,
            IsDefaultEnabled: true,
            SortOrder: index + 1,
            SupportsEmail: true,
            SupportsSms: true))
        .ToList();
}
