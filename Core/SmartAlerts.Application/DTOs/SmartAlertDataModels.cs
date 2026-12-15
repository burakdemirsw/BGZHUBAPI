using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Şirketin kanal olarak seçilebilecek eklentisi. ProviderCode normalize edilmiş koddur (ör. "ikas").</summary>
public sealed record SmartAlertChannel(
    Guid CompanyExtensionId,
    Guid CompanyId,
    string ProviderCode,
    string Name,
    bool IsReady);

/// <summary>Kargoya verilmeyi bekleyen sipariş.</summary>
public sealed record SmartAlertWaitingOrder(string OrderNumber, DateTime ShipByDate, DateTime FirstSeenDate);

/// <summary>Sitedeki ürünle henüz eşleşmemiş sipariş satırı.</summary>
public sealed record SmartAlertUnmatchedLine(Guid LineId, Guid CompanyExtensionId, string? ExternalProductId, string? Barcode, string? StockCode);

/// <summary>Kara listedeki müşterinin kargoya verilmemiş siparişi; ad ve not firmanın kara liste kaydındandır.</summary>
public sealed record SmartAlertBlacklistOrder(
    Guid OrderId,
    Guid CompanyExtensionId,
    string OrderNumber,
    DateTime OrderDate,
    string CustomerName,
    string? Note);

/// <summary>İade edilen barkodun satışı.</summary>
public sealed record SmartAlertBarcodeSale(string Barcode, Guid? ProductId, int Quantity);

/// <summary>İade talebindeki ürün satırı. <see cref="ReasonName"/> şirketin tanımladığı iade nedenidir.</summary>
public sealed record SmartAlertReturnLine(string Barcode, string? ProductName, int Quantity, string? ReasonName);

/// <summary>Kontrol işinin ayarları (dbo.BackgroundJobs: SMART_ALERT_CHECK).</summary>
public sealed class SmartAlertCheckOptions
{
    public const string SectionName = "SmartAlertCheck";

    /// <summary>Görev çalışsın mı (ilk değer; sonrası BackgroundJobs.IsEnabled). Yalnız uygulamayı açan şirketlere bakar.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Görevin sırayı kontrol etme aralığı (saniye).</summary>
    public int PollSeconds { get; set; } = 300;

    /// <summary>Aynı anda kontrol edilen şirket sayısı.</summary>
    public int MaxParallelism { get; set; } = 4;

    /// <summary>Bir kanalın siparişlerinin iki okuması arasındaki süre (dakika).</summary>
    public int OrderIntervalMinutes { get; set; } = 15;

    /// <summary>Bir sitenin stok ve fiyatlarının iki okuması arasındaki süre (dakika).</summary>
    public int ProductIntervalMinutes { get; set; } = 60;

    /// <summary>Kanal ilk izlendiğinde geriye dönük okunan gün.</summary>
    public int InitialLookbackDays { get; set; } = 30;

    /// <summary>Bir ürün taramasında okunan en fazla sayfa (sayfa başına 100 ürün).</summary>
    public int MaxProductPages { get; set; } = 300;
}
