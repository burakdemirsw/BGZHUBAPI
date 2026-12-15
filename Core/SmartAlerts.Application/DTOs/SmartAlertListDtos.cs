using System;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uyarı listesinin süzgeci. Tarihler Türkiye günüdür, bitiş günü dahildir.</summary>
/// <param name="AutomationId">Yalnız bu otomasyonun uyarıları; boşsa hepsi.</param>
/// <param name="Status">open (süren), dismissed (kullanıcının kapattığı, süren), resolved (sona eren); boşsa hepsi.</param>
public sealed record SmartAlertPagedRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    Guid? AutomationId = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <param name="AutomationName">Uyarıyı açan otomasyonun adı; otomasyon silindiyse null.</param>
/// <param name="TriggerName">Olayın adı (ör. "Stok azaldı").</param>
public sealed record SmartAlertResponse(
    Guid Id,
    Guid? AutomationId,
    string? AutomationName,
    string TriggerCode,
    string TriggerName,
    string Icon,
    string Title,
    string Detail,
    string? SourceName,
    string? LinkUrl,
    string Status,
    DateTime CreatedDate,
    DateTime? ResolvedDate,
    DateTime? DismissedDate);

/// <summary>Süren uyarıyı kapatır; durum düzelip yeniden oluşana kadar tekrar bildirilmez.</summary>
public sealed record DismissSmartAlertRequest(Guid Id);
