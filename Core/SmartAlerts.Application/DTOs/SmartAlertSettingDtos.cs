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
/// <param name="LastOrderDate">Siparişlerin eksiksiz okunduğu son an (UTC).</param>
/// <param name="IsCatchingUp">Geçmiş siparişler hâlâ okunuyor (ilk okuma ya da uzun kesinti sonrası); <c>LastOrderDate</c>'ten sonrası henüz alınmadı.</param>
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
    bool IsCatchingUp,
    string? OrderError,
    DateTime? LastProductDate,
    string? ProductError);

/// <summary>Uygulamayı açar / kapatır ve izlenecek kanalları seçer; listede olmayan kanal izlenmez.</summary>
public sealed record SaveSmartAlertSettingsRequest(bool IsEnabled, List<Guid> SourceIds);

/// <summary>Uyarı durumu ve şirketin seçimi.</summary>
/// <param name="IsAvailable">Seçili kanallarla çalışabilir mi.</param>
/// <param name="UnavailableReason">Çalışamıyorsa neyin eksik olduğu.</param>
/// <param name="ProductSelection">Ürünlerin elle seçilmesi; ürüne bakmayan uyarıda null.</param>
/// <param name="CustomerList">Kara liste; şirketin müşteri listesine bakmayan uyarıda null.</param>
public sealed record SmartAlertRuleResponse(
    string Code,
    string Name,
    string Description,
    string Icon,
    bool IsEnabled,
    bool IsAvailable,
    string? UnavailableReason,
    List<SmartAlertRuleParameterResponse> Parameters,
    SmartAlertRuleProductSelectionResponse? ProductSelection,
    SmartAlertRuleCustomerListResponse? CustomerList = null);

/// <summary>Uyarının baktığı kara liste: ekrandaki adı, açıklaması ve şirketin eklediği müşteriler (ada göre sıralı).</summary>
public sealed record SmartAlertRuleCustomerListResponse(
    string Label,
    string Description,
    int MaxCount,
    List<SmartAlertBlacklistCustomerResponse> Customers);

/// <summary>Kara listedeki müşteri; siparişte telefonundan ya da e-postasından tanınır.</summary>
public sealed record SmartAlertBlacklistCustomerResponse(Guid Id, string FullName, string? Phone, string? Email, string? Note);

/// <summary>Uyarının hangi ürünlere bakacağı: iki seçenek, şirketin seçimi ve elle seçtiği ürünler.</summary>
/// <param name="Default">Uyarının kendi ölçüsü (ör. "Bütün ürünler").</param>
/// <param name="OnlySelected">Yalnız elle seçilen ürünler.</param>
/// <param name="AddsToDefault">Elle seçilenler birinci seçenekte de izlenir; false ise liste yalnız ikinci seçenekte kullanılır.</param>
/// <param name="IsOnlySelected">Şirketin seçimi ikinci seçenek mi.</param>
public sealed record SmartAlertRuleProductSelectionResponse(
    SmartAlertProductOption Default,
    SmartAlertProductOption OnlySelected,
    bool AddsToDefault,
    bool IsOnlySelected,
    int MaxCount,
    List<SmartAlertProductResponse> Products);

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
/// <param name="OnlySelectedProducts">Yalnız elle seçilen ürünlere mi bakılsın; null ise seçim değişmez.</param>
/// <param name="ProductIds">Elle seçilen ürünlerin tamamı (listede olmayan ürün seçimden çıkar); null ise liste değişmez.</param>
/// <param name="Customers">Kara listenin tamamı (listede olmayan müşteri çıkar); null ise liste değişmez.</param>
public sealed record SaveSmartAlertRuleItem(
    string Code,
    bool IsEnabled,
    Dictionary<string, int>? Values = null,
    bool? OnlySelectedProducts = null,
    List<Guid>? ProductIds = null,
    List<SaveSmartAlertBlacklistCustomer>? Customers = null);

/// <summary>Kara listedeki müşteri; telefon ya da e-postadan en az biri yazılır.</summary>
/// <param name="Id">Listedeki kaydı; yeni eklenen müşteride (ya da artık olmayan kayıtta) null, yeni kayıt açılır.</param>
public sealed record SaveSmartAlertBlacklistCustomer(Guid? Id, string? FullName, string? Phone, string? Email, string? Note);
