using System;
using SmartAlerts.Domain.Constants;
using SmartAlerts.Domain.Entities;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Otomasyonun başlangıç ve bitiş tarihinin yorumu; günler Türkiye günüdür, bitiş günü dahildir.</summary>
internal static class SmartAlertSchedule
{
    /// <summary>Tarih aralığının verilen gündeki durumu (SmartAlertCodes.ScheduleStatuses).</summary>
    public static string StatusOf(SmartAlertAutomation automation, DateOnly today)
    {
        if (automation.EndDate < today)
            return SmartAlertCodes.ScheduleStatuses.Ended;
        return automation.StartDate > today ? SmartAlertCodes.ScheduleStatuses.Upcoming : SmartAlertCodes.ScheduleStatuses.Active;
    }

    /// <summary>Otomasyon açık ve bugün tarih aralığının içinde mi.</summary>
    public static bool IsRunning(SmartAlertAutomation automation, DateOnly today)
        => automation.IsEnabled && StatusOf(automation, today) == SmartAlertCodes.ScheduleStatuses.Active;
}
