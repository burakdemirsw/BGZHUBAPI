using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>Şirketin seçebileceği eklenti (e-ticaret sitesi ya da SMS terminali).</summary>
/// <param name="IsEnabled">Eklenti şirkette açık mı.</param>
/// <param name="IsSupported">Uygulama bu eklentiyle çalışabiliyor mu (e-ticaret sitesinde Ticimax, ikas ve Shopify).</param>
/// <param name="ExtensionId">Eklenti tanımı (dbo.ExtensionDefinitions.Id); bağlantı bilgileri bununla okunur.</param>
public sealed record OrderSmsExtensionOption(
    Guid CompanyExtensionId,
    Guid ExtensionId,
    string Code,
    string Name,
    bool IsEnabled,
    bool IsSupported);

/// <summary>Uygulamanın desteklediği ama şirkete henüz eklenmemiş eklenti (kurulum sihirbazı ekleyip seçtirir).</summary>
public sealed record OrderSmsAddableExtension(
    Guid ExtensionId,
    string Code,
    string Name);

/// <summary>Şirketin E-Ticaret SMS ayarı ve seçilebilecek eklentiler.</summary>
/// <param name="SourceOptions">Şirkete eklenmiş e-ticaret siteleri (açık / kapalı).</param>
/// <param name="AddableSources">Desteklenen ama şirkete eklenmemiş e-ticaret siteleri.</param>
/// <param name="LookbackHours">Son bu kadar saatte durumu değişen siparişlere SMS gider.</param>
/// <param name="IsQuietHoursEnabled">Sessiz saatler açık mı: aralıktaki SMS'ler bekletilir, bitince gönderilir.</param>
/// <param name="QuietHoursStart">Sessiz saatin başlangıcı (HH:mm, Türkiye saati).</param>
/// <param name="QuietHoursEnd">Sessiz saatin bitişi (HH:mm, Türkiye saati); başlangıçtan küçükse ertesi gündür.</param>
public sealed record OrderSmsSettingsResponse(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId,
    DateTime? ActivatedDate,
    int LookbackHours,
    List<OrderSmsExtensionOption> SourceOptions,
    List<OrderSmsExtensionOption> SmsOptions,
    List<OrderSmsAddableExtension> AddableSources,
    List<OrderSmsAddableExtension> AddableSmsTerminals,
    bool IsQuietHoursEnabled,
    string QuietHoursStart,
    string QuietHoursEnd);

/// <summary>Ayarı kaydeder. Uygulama açılacaksa site ve SMS terminali zorunludur.</summary>
/// <param name="LookbackHours">Geriye bakma süresi (saat, 1-168); verilmezse kayıtlı değer korunur.</param>
/// <param name="IsQuietHoursEnabled">Sessiz saatler; verilmezse kayıtlı değer korunur.</param>
/// <param name="QuietHoursStart">HH:mm (Türkiye saati); verilmezse kayıtlı değer korunur.</param>
/// <param name="QuietHoursEnd">HH:mm (Türkiye saati); verilmezse kayıtlı değer korunur.</param>
public sealed record SaveOrderSmsSettingsRequest(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId,
    int? LookbackHours = null,
    bool? IsQuietHoursEnabled = null,
    string? QuietHoursStart = null,
    string? QuietHoursEnd = null);

/// <summary>
/// Uygulamanın çalışma durumu: hazır mı, bildirim (webhook), son elle tarama, gönderim sayıları ve çalışmayı engelleyen maddeler
/// (<see cref="Warnings"/>, Türkçe). <see cref="Warnings"/> boşsa <see cref="IsReady"/> true'dur.
/// </summary>
/// <param name="IsWebhookConfigured">Seçili sitenin bildirim (webhook) bilgileri oluşturuldu mu; SMS bildirimle gider, oluşturulmadıysa gitmez.</param>
/// <param name="LastRunDate">Son elle taramanın zamanı (UTC); hiç taranmadıysa null.</param>
/// <param name="LastRunStatus">"succeeded" / "failed"; hiç taranmadıysa null.</param>
/// <param name="LastWebhookDate">Seçili site için son bildirimin geldiği an (UTC).</param>
/// <param name="WebhookTodayCount">Bugün (Türkiye günü) gelen bildirim sayısı.</param>
/// <param name="HeldCount">Sessiz saatin bitmesini bekleyen SMS sayısı.</param>
/// <param name="QuietUntilDate">Şu an sessiz saatteyse biteceği an (UTC), değilse null.</param>
public sealed record OrderSmsStatusResponse(
    bool IsReady,
    bool IsEnabled,
    bool IsSourceReady,
    bool IsSmsReady,
    bool IsWebhookConfigured,
    int ActiveTemplateCount,
    int UnmappedCargoCount,
    DateTime? LastRunDate,
    string? LastRunStatus,
    string? LastErrorMessage,
    DateTime? LastSyncedDate,
    int SentTodayCount,
    int FailedCount,
    int WaitingCount,
    int LookbackHours,
    DateTime? LastWebhookDate,
    int WebhookTodayCount,
    List<string> Warnings,
    int HeldCount,
    DateTime? QuietUntilDate);

/// <summary>Seçili SMS terminaliyle deneme SMS'i. Durum verilirse seçili sitedeki o durumun metni örnek değerlerle gönderilir.</summary>
public sealed record SendOrderSmsTestRequest(
    string PhoneNumber,
    string? OrderStatusCode);

/// <summary>Deneme SMS'inin sonucu.</summary>
public sealed record OrderSmsTestResponse(
    bool IsSuccess,
    string Message,
    string? ErrorMessage);
