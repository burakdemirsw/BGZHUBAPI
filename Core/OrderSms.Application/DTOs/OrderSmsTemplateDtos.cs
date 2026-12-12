using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>
/// Sipariş durumunun seçili e-ticaret sitesindeki SMS metni. Şirket metin yazmadıysa durumun önerilen metni döner
/// (<see cref="IsCustomized"/> false, <see cref="IsActive"/> false).
/// </summary>
/// <param name="StatusCode">Sitenin durum kodu (Ticimax'ta 1-18).</param>
/// <param name="MaxOrderAgeHours">Sipariş bundan (saat) eskiyse bu durumun SMS'i gitmez; boşsa sınır yok.</param>
/// <param name="RequiresTracking">Metin takip numarası / linki içeriyor mu; içeriyorsa SMS takip numarası gelince gider.</param>
public sealed record OrderSmsTemplateResponse(
    string StatusCode,
    string StatusName,
    string? Description,
    string Template,
    bool IsActive,
    bool IsCustomized,
    bool RequiresTracking,
    int? MaxOrderAgeHours);

/// <summary>Metinde kullanılabilecek yer tutucu ve deneme SMS'indeki örnek değeri.</summary>
public sealed record OrderSmsPlaceholderResponse(
    string Key,
    string Description,
    string SampleValue);

/// <summary>
/// Ayarda seçili e-ticaret sitesinin bütün sipariş durumları, şirketin metinleri ve yer tutucular. Site seçilmediyse
/// <see cref="SourceCompanyExtensionId"/> null ve <see cref="Templates"/> boştur.
/// </summary>
/// <param name="SourceProviderCode">Sitenin sağlayıcısı (ticimax).</param>
public sealed record OrderSmsTemplatesResponse(
    Guid? SourceCompanyExtensionId,
    string? SourceName,
    string? SourceProviderCode,
    List<OrderSmsTemplateResponse> Templates,
    List<OrderSmsPlaceholderResponse> Placeholders,
    int MaxTemplateLength);

/// <summary>Seçili sitedeki bir durumun metnini ekler ya da günceller. Metin boş olamaz.</summary>
public sealed record SaveOrderSmsTemplateRequest(
    string StatusCode,
    string Template,
    bool IsActive);

/// <summary>
/// Seçili sitedeki durumların metinlerini tek seferde kaydeder (kurulum sihirbazı). Açık durumun metni zorunludur;
/// kapalı durumun metni boşsa daha önce kaydedilmiş metni korunur, hiç kaydı yoksa satır açılmaz.
/// </summary>
public sealed record SaveAllOrderSmsTemplatesRequest(
    List<SaveOrderSmsTemplateRequest> Templates);
