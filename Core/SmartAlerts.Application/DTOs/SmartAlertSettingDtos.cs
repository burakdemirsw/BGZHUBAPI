using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uygulamanın durumu: açık mı, izlenen kanallar, uyarı sayıları ve eksikler.</summary>
/// <param name="LastCheckDate">Kanalların en son okunduğu an (UTC).</param>
/// <param name="Warnings">Uyarıların çalışmasını engelleyen eksikler, müşterinin diliyle.</param>
public sealed record SmartAlertOverviewResponse(
    bool IsEnabled,
    DateTime? ActivatedDate,
    List<SmartAlertSourceResponse> Sources,
    int OpenCount,
    int OpenedTodayCount,
    DateTime? LastCheckDate,
    List<string> Warnings);

/// <summary>Şirketin izleyebileceği satış kanalı ve okuma durumu.</summary>
/// <param name="IsReady">Bağlantı testi geçti, veri okunabilir.</param>
/// <param name="HasProducts">Stok ve fiyatı okunur (e-ticaret sitesi).</param>
/// <param name="HasShipDeadline">Kargoya son verme süresini bildirir (pazaryeri).</param>
/// <param name="OrderError">Son sipariş okuması başarısızsa nedeni.</param>
/// <param name="ProductError">Son ürün okuması başarısızsa nedeni.</param>
public sealed record SmartAlertSourceResponse(
    Guid CompanyExtensionId,
    string ProviderCode,
    string Name,
    bool IsSelected,
    bool IsReady,
    bool HasProducts,
    bool HasShipDeadline,
    DateTime? LastOrderDate,
    string? OrderError,
    DateTime? LastProductDate,
    string? ProductError);

/// <summary>Uygulamayı açar / kapatır ve izlenecek kanalları seçer; listede olmayan kanal izlenmez.</summary>
public sealed record SaveSmartAlertSettingsRequest(bool IsEnabled, List<Guid> SourceIds);

/// <summary>Uyarı durumu ve şirketin seçimi.</summary>
/// <param name="IsAvailable">Seçili kanallarla çalışabilir mi.</param>
/// <param name="UnavailableReason">Çalışamıyorsa neyin eksik olduğu.</param>
public sealed record SmartAlertRuleResponse(
    string Code,
    string Name,
    string Description,
    string Icon,
    bool IsEnabled,
    bool IsAvailable,
    string? UnavailableReason,
    List<SmartAlertRuleParameterResponse> Parameters);

/// <summary>Uyarının şirketin değiştirebildiği sınırı.</summary>
public sealed record SmartAlertRuleParameterResponse(
    string Key,
    string Label,
    string Unit,
    string? Description,
    int DefaultValue,
    int MinValue,
    int MaxValue,
    int Value);

/// <summary>Uyarı durumlarının seçimini kaydeder; listede olmayan durum değişmez.</summary>
public sealed record SaveSmartAlertRulesRequest(List<SaveSmartAlertRuleItem> Rules);

/// <summary>Bir uyarının seçimi; <see cref="Values"/>'da olmayan sınır değişmez.</summary>
public sealed record SaveSmartAlertRuleItem(string Code, bool IsEnabled, Dictionary<string, int>? Values = null);
