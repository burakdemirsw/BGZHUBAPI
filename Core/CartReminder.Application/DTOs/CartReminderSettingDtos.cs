using System;
using System.Collections.Generic;

namespace CartReminder.Application.DTOs;

/// <summary>Şirketin seçebileceği eklenti (e-ticaret sitesi ya da SMS terminali).</summary>
/// <param name="ExtensionId">Eklenti tanımı (dbo.ExtensionDefinitions.Id); bağlantı bilgileri bununla okunur.</param>
/// <param name="IsEnabled">Eklenti şirkette açık mı.</param>
/// <param name="IsSupported">Uygulama bu eklentiyle çalışabiliyor mu (e-ticaret sitesinde Ticimax, ikas, Shopify).</param>
/// <param name="Features">E-ticaret sitesinin uygulamada desteklediği özellikler; SMS terminalinde ve desteklenmeyen sitede null.</param>
public sealed record CartReminderExtensionOption(
    Guid CompanyExtensionId,
    Guid ExtensionId,
    string Code,
    string Name,
    bool IsEnabled,
    bool IsSupported,
    CartReminderSiteFeatures? Features = null);

/// <summary>Uygulamanın desteklediği ama şirkete henüz eklenmemiş eklenti (kurulum sihirbazı ekleyip seçtirir).</summary>
/// <param name="Features">E-ticaret sitesinin uygulamada desteklediği özellikler; SMS terminalinde null.</param>
public sealed record CartReminderAddableExtension(
    Guid ExtensionId,
    string Code,
    string Name,
    CartReminderSiteFeatures? Features = null);

/// <summary>SMS metninde kullanılabilecek yer tutucu.</summary>
/// <param name="IsVoucherOnly">Yalnız hediye çekli metinde kullanılır.</param>
public sealed record CartReminderPlaceholderResponse(
    string Key,
    string Description,
    string SampleValue,
    bool IsVoucherOnly);

/// <summary>Şirketin Sepet Hatırlatma ayarı, hediye çeki ayarı ve seçilebilecek eklentiler.</summary>
/// <param name="DelayMinutes">Siparişten sonra hatırlatma için beklenen süre (dk).</param>
/// <param name="SendStart">Gönderimin başladığı saat (HH:mm, Türkiye saati).</param>
/// <param name="SendEnd">Gönderimin bittiği saat (HH:mm, Türkiye saati); sonrası ertesi güne kalır.</param>
/// <param name="RequiresSmsPermission">Yalnız sitede SMS izni olan üyelere gönderilir.</param>
/// <param name="MinimumOrderAmount">Tutarı bundan düşük siparişe SMS gitmez; 0: sınır yok.</param>
/// <param name="PhoneCooldownDays">Aynı numaraya ikinci bir siparişi için SMS gitmeden önce geçecek gün; 0: sınır yok.</param>
/// <param name="Template">Hediye çeki verilmeyen SMS'in metni.</param>
/// <param name="VoucherTemplate">Hediye çekli SMS'in metni.</param>
/// <param name="StoreUrl">{StoreUrl} adresi; boşsa sitenin adresi kullanılır.</param>
public sealed record CartReminderSettingsResponse(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId,
    DateTime? ActivatedDate,
    int DelayMinutes,
    string SendStart,
    string SendEnd,
    bool RequiresSmsPermission,
    decimal MinimumOrderAmount,
    int PhoneCooldownDays,
    string Template,
    string VoucherTemplate,
    string? StoreUrl,
    CartReminderVoucherSettingResponse Voucher,
    List<CartReminderExtensionOption> SourceOptions,
    List<CartReminderExtensionOption> SmsOptions,
    List<CartReminderAddableExtension> AddableSources,
    List<CartReminderAddableExtension> AddableSmsTerminals,
    List<CartReminderPlaceholderResponse> Placeholders);

/// <summary>Uygulamayı açar / kapatır, siteyi ve SMS terminalini seçer. Açılacaksa ikisi de zorunludur.</summary>
public sealed record SaveCartReminderSettingsRequest(
    bool IsEnabled,
    Guid? SourceCompanyExtensionId,
    Guid? SmsCompanyExtensionId);

/// <summary>Kime, ne zaman gönderileceği. Saatler HH:mm (Türkiye saati).</summary>
public sealed record SaveCartReminderRulesRequest(
    int DelayMinutes,
    string SendStart,
    string SendEnd,
    bool RequiresSmsPermission,
    decimal MinimumOrderAmount,
    int PhoneCooldownDays);

/// <summary>SMS metinleri ve mağaza bağlantısı.</summary>
public sealed record SaveCartReminderTemplatesRequest(
    string Template,
    string VoucherTemplate,
    string? StoreUrl);

/// <summary>
/// Uygulamanın çalışma durumu: hazır mı, son tarama, gönderim sayıları ve çalışmayı engelleyen maddeler
/// (<see cref="Warnings"/>, Türkçe). <see cref="Warnings"/> boşsa <see cref="IsReady"/> true'dur.
/// </summary>
/// <param name="LastRunStatus">"succeeded" / "failed"; hiç taranmadıysa null.</param>
/// <param name="FailedCount">Son 7 günde gönderilemeyenler.</param>
/// <param name="SkippedCount">Son 7 günde SMS gerekmeyen ya da gönderilemeyecek siparişler.</param>
/// <param name="VoucherFailedCount">Son 7 günde hediye çeki açılamayıp çeksiz giden hatırlatmalar.</param>
/// <param name="LastVoucherError">Son açılamayan çekin nedeni.</param>
public sealed record CartReminderStatusResponse(
    bool IsReady,
    bool IsEnabled,
    bool IsSourceReady,
    bool IsSmsReady,
    bool IsVoucherEnabled,
    DateTime? LastRunDate,
    string? LastRunStatus,
    string? LastErrorMessage,
    int WaitingCount,
    int SentTodayCount,
    int SentCount,
    int FailedCount,
    int SkippedCount,
    int VoucherFailedCount,
    string? LastVoucherError,
    List<string> Warnings);
