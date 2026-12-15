using System;

namespace SmartAlerts.Application.DTOs;

/// <summary>Şirketin izlenecek site olarak seçilebilecek eklentisi. ProviderCode normalize edilmiş koddur (ör. "ticimax").</summary>
public sealed record SmartAlertChannel(
    Guid CompanyExtensionId,
    Guid CompanyId,
    string ProviderCode,
    string Name,
    bool IsReady);

/// <summary>Siparişin kayıtlı (önceki) durumu: SmartAlertCodes.OrderStatuses ve iptalin fark edildiği an.</summary>
public sealed record SmartAlertOrderState(byte StatusCode, DateTime? CancelledDate);
