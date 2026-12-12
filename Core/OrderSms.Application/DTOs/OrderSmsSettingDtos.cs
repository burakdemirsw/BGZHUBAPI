using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>Şirketin seçebileceği eklenti (e-ticaret sitesi ya da SMS terminali).</summary>
/// <param name="IsEnabled">Eklenti şirkette açık mı.</param>
/// <param name="IsSupported">Uygulama bu eklentiyle çalışabiliyor mu (e-ticaret sitesinde şimdilik yalnız Ticimax).</param>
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
/// <param name="WebhookUserName">Ticimax bildiriminin kullanıcı adı; bilgiler oluşturulmadıysa null.</param>
/// <param name="IsWebhookConfigured">Bildirimin şifresi oluşturuldu mu (şifre yalnız oluşturulunca döner).</param>
public sealed record OrderSmsSettingsResponse(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId,
    DateTime? ActivatedDate,
    int LookbackHours,
    string? WebhookUserName,
    bool IsWebhookConfigured,
    List<OrderSmsExtensionOption> SourceOptions,
    List<OrderSmsExtensionOption> SmsOptions,
    List<OrderSmsAddableExtension> AddableSources,
    List<OrderSmsAddableExtension> AddableSmsTerminals);

/// <summary>Ayarı kaydeder. Uygulama açılacaksa site ve SMS terminali zorunludur.</summary>
/// <param name="LookbackHours">Geriye bakma süresi (saat, 1-168); verilmezse kayıtlı değer korunur.</param>
public sealed record SaveOrderSmsSettingsRequest(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId,
    int? LookbackHours = null);

/// <summary>
/// Ticimax bildiriminin (webhook) bilgileri. Şifre yalnız bu yanıtta görünür (veritabanında özeti saklanır); yeniden
/// oluşturulunca eski şifre geçersiz olur.
/// </summary>
public sealed record OrderSmsWebhookCredentialsResponse(
    string UserName,
    string Password);

/// <summary>
/// Uygulamanın çalışma durumu: hazır mı, son tarama, gönderim sayıları ve çalışmayı engelleyen maddeler
/// (<see cref="Warnings"/>, Türkçe). <see cref="Warnings"/> boşsa <see cref="IsReady"/> true'dur.
/// </summary>
/// <param name="LastRunStatus">"succeeded" / "failed"; hiç taranmadıysa null.</param>
/// <param name="IsWebhookActive">Son 24 saatte seçili site için Ticimax bildirimi geldi mi; geldiyse SMS bildirimle anında gider, tarama yedektir.</param>
/// <param name="LastWebhookDate">Seçili site için son bildirimin geldiği an (UTC).</param>
/// <param name="WebhookTodayCount">Bugün (Türkiye günü) gelen bildirim sayısı.</param>
public sealed record OrderSmsStatusResponse(
    bool IsReady,
    bool IsEnabled,
    bool IsSourceReady,
    bool IsSmsReady,
    bool IsJobEnabled,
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
    bool IsWebhookActive,
    DateTime? LastWebhookDate,
    int WebhookTodayCount,
    List<string> Warnings);

/// <summary>Seçili SMS terminaliyle deneme SMS'i. Durum verilirse seçili sitedeki o durumun metni örnek değerlerle gönderilir.</summary>
public sealed record SendOrderSmsTestRequest(
    string PhoneNumber,
    string? OrderStatusCode);

/// <summary>Deneme SMS'inin sonucu.</summary>
public sealed record OrderSmsTestResponse(
    bool IsSuccess,
    string Message,
    string? ErrorMessage);
