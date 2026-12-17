using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uygulamanın durumu: açık mı, izlenen siteler, otomasyon ve uyarı sayıları, eksikler.</summary>
/// <param name="EnabledAutomationCount">Açık otomasyonlar; bitiş tarihi geçen sayılmaz, başlangıcı gelmeyen sayılır.</param>
/// <param name="Warnings">Uyarıların çalışmasını engelleyen eksikler, müşterinin diliyle.</param>
public sealed record SmartAlertOverviewResponse(
    bool IsEnabled,
    DateTime? ActivatedDate,
    List<SmartAlertSourceResponse> Sources,
    int AutomationCount,
    int EnabledAutomationCount,
    int OpenCount,
    int OpenedTodayCount,
    List<string> Warnings);

/// <summary>Şirketin izleyebileceği site (bildirim gönderen e-ticaret sitesi) ve ürün listesinin okunma durumu.</summary>
/// <param name="IsReady">Bağlantı testi geçti, veri okunabilir.</param>
/// <param name="IsReadingProducts">Ürün listesi şu an okunuyor (site seçilince ya da Yenile'ye basılınca).</param>
/// <param name="LastProductDate">Ürün listesinin en son eksiksiz okunduğu an (UTC).</param>
/// <param name="ProductError">Son ürün listesi okuması başarısızsa nedeni.</param>
/// <param name="ProductCount">Sitede bilinen ürün sayısı (siteden kalkanlar hariç).</param>
public sealed record SmartAlertSourceResponse(
    Guid CompanyExtensionId,
    string ProviderCode,
    string Name,
    bool IsSelected,
    bool IsReady,
    bool IsReadingProducts,
    DateTime? LastProductDate,
    string? ProductError,
    int ProductCount);

/// <summary>Uygulamayı açar / kapatır ve izlenecek siteleri seçer; listede olmayan site izlenmez.</summary>
public sealed record SaveSmartAlertSettingsRequest(bool IsEnabled, List<Guid> SourceIds);
