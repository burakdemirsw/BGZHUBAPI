using System;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uyarı listesinin süzgeci. Tarihler Türkiye günüdür, bitiş günü dahildir.</summary>
/// <param name="Status">open (süren), dismissed (kullanıcının kapattığı, süren), resolved (düzelen); boşsa hepsi.</param>
public sealed record SmartAlertPagedRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? RuleCode = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

public sealed record SmartAlertResponse(
    Guid Id,
    string RuleCode,
    string RuleName,
    string Title,
    string Detail,
    string? SourceName,
    string? LinkUrl,
    string Status,
    DateTime CreatedDate,
    DateTime? ResolvedDate,
    DateTime? DismissedDate);

/// <summary>Süren uyarıyı kapatır; durum düzelip yeniden bozulana kadar tekrar açılmaz.</summary>
public sealed record DismissSmartAlertRequest(Guid Id);
