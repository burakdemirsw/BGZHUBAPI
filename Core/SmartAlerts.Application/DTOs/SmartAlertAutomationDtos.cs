using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Otomasyon kurulurken seçilenler: konular (ürün, sipariş, müşteri), her konunun olayları ve sınırlar.</summary>
/// <param name="MaxScheduleDays">Bitiş tarihi başlangıçtan en çok bu kadar gün sonra olabilir.</param>
public sealed record SmartAlertCatalogResponse(
    List<SmartAlertSubjectResponse> Subjects,
    int MaxAutomations,
    int MaxSelectedProducts,
    int MaxCustomers,
    int MaxScheduleDays);

/// <summary>Otomasyonun konusu; olaylar ekrandaki sırayladır.</summary>
public sealed record SmartAlertSubjectResponse(
    string Code,
    string Name,
    string Description,
    string Icon,
    List<SmartAlertTriggerResponse> Triggers);

/// <summary>Otomasyonun olayı ve ayarlanabilenleri.</summary>
/// <param name="ProductSelection">Ürünlerin elle seçilmesi; ürüne bakmayan olayda null.</param>
/// <param name="CustomerList">Müşteri listesi; listeye bakmayan olayda null.</param>
public sealed record SmartAlertTriggerResponse(
    string Code,
    string Name,
    string Description,
    string Icon,
    List<SmartAlertParameterDefinition> Parameters,
    SmartAlertProductSelectionDefinition? ProductSelection,
    SmartAlertCustomerListDefinition? CustomerList);

/// <summary>Şirketin kurduğu otomasyon.</summary>
/// <param name="Summary">Koşulların kısa yazılışı (ör. "Stok sınırı: 5 adet · 3 seçili ürün").</param>
/// <param name="Values">Sınırların değeri, anahtara göre; olayın bütün sınırları bulunur.</param>
/// <param name="Products">Elle seçilen ürünler ve varyasyonlar, ada göre.</param>
/// <param name="ProductGroups">Seçilen ürün grupları, ada göre; grubun o anki ürünleri de izlenir.</param>
/// <param name="Customers">Müşteri listesi, ada göre; listeye bakmayan olayda boş.</param>
/// <param name="StartDate">Çalışmaya başladığı gün (Türkiye günü); null yalnız tarih zorunlu olmadan önce kurulan otomasyonda (kurulunca başladı).</param>
/// <param name="EndDate">Çalıştığı son gün (dahil); null yalnız tarih zorunlu olmadan önce kurulan otomasyonda (kapatılana kadar çalışır).</param>
/// <param name="ScheduleStatus">Tarih aralığının bugünkü durumu: active, upcoming (başlamadı), ended (süresi doldu).</param>
/// <param name="OpenAlertCount">Otomasyonun süren uyarıları.</param>
/// <param name="LastAlertDate">Otomasyonun en son uyarı açtığı an (UTC).</param>
public sealed record SmartAlertAutomationResponse(
    Guid Id,
    string Name,
    string SubjectCode,
    string TriggerCode,
    string TriggerName,
    string Icon,
    bool IsEnabled,
    string Summary,
    Dictionary<string, int> Values,
    bool OnlySelectedProducts,
    List<SmartAlertProductResponse> Products,
    List<SmartAlertProductGroupRef> ProductGroups,
    List<SmartAlertCustomerResponse> Customers,
    DateOnly? StartDate,
    DateOnly? EndDate,
    string ScheduleStatus,
    int OpenAlertCount,
    DateTime? LastAlertDate,
    DateTime CreatedDate);

/// <summary>Otomasyonun müşteri listesindeki kişi; siparişte telefonundan ya da e-postasından tanınır.</summary>
public sealed record SmartAlertCustomerResponse(Guid Id, string FullName, string? Phone, string? Email, string? Note);

/// <summary>Otomasyonu kurar (<see cref="Id"/> boş) ya da düzenler. Düzenlemede olay değişmez.</summary>
/// <param name="Name">Boşsa olayın adı yazılır.</param>
/// <param name="Values">Sınırların değeri; olmayan sınır varsayılanını alır.</param>
/// <param name="OnlySelectedProducts">Yalnız elle seçilen ürünlere bakılsın mı (ürüne bakan olayda).</param>
/// <param name="ProductIds">Bütün varyasyonlarıyla elle seçilen ürünlerin tamamı; listede olmayan ürün seçimden çıkar.</param>
/// <param name="Customers">Müşteri listesinin tamamı (listeye bakan olayda); listede olmayan müşteri çıkar.</param>
/// <param name="ProductGroupIds">
/// Seçilen ürün gruplarının tamamı (ürüne bakan olayda); listede olmayan grup seçimden çıkar. Ürünler ve gruplar birlikte
/// seçilebilir, yalnız seçilenlere bakılırken en az biri dolu olmalıdır.
/// </param>
/// <param name="StartDate">Zorunlu: çalışmaya başlayacağı gün (yyyy-MM-dd, Türkiye günü).</param>
/// <param name="VariantIds">
/// Tek tek seçilen varyasyonların tamamı (ürünün yalnız bazı bedenleri / renkleri); ürünü <paramref name="ProductIds"/>'te de
/// olan varyasyon yok sayılır.
/// </param>
/// <param name="EndDate">
/// Zorunlu: çalışacağı son gün (yyyy-MM-dd, dahil); başlangıçtan önce ve başlangıçtan 30 günden sonra olamaz. Yeni yazılan bitiş
/// geçmiş gün olamaz.
/// </param>
public sealed record SaveSmartAlertAutomationRequest(
    Guid? Id,
    string? Name,
    string TriggerCode,
    bool IsEnabled,
    Dictionary<string, int>? Values = null,
    bool OnlySelectedProducts = false,
    List<Guid>? ProductIds = null,
    List<SaveSmartAlertCustomer>? Customers = null,
    List<Guid>? ProductGroupIds = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    List<Guid>? VariantIds = null);

/// <summary>Listedeki müşteri; telefon ya da e-postadan en az biri yazılır.</summary>
/// <param name="Id">Listedeki kaydı; yeni eklenen müşteride null, yeni kayıt açılır.</param>
public sealed record SaveSmartAlertCustomer(Guid? Id, string? FullName, string? Phone, string? Email, string? Note);

/// <summary>Otomasyonu açar / kapatır; kapanan otomasyonun süren uyarıları sona erer.</summary>
public sealed record SetSmartAlertAutomationEnabledRequest(Guid Id, bool IsEnabled);

/// <summary>Otomasyonu siler; geçmiş uyarıları listede kalır.</summary>
public sealed record DeleteSmartAlertAutomationRequest(Guid Id);
