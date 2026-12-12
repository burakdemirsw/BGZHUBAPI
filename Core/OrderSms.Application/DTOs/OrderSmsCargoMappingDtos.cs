using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>Sitedeki kargo firması ve uygulamadaki karşılığı.</summary>
/// <param name="CargoExtensionId">Uygulamadaki kargo (dbo.ExtensionDefinitions.Id); boşsa eşlenmemiş.</param>
/// <param name="IsAutoCreated">Satır siparişlerden kendiliğinden açıldıysa true.</param>
public sealed record OrderSmsCargoMappingResponse(
    Guid Id,
    string ExternalCargoCode,
    string ExternalCargoName,
    Guid? CargoExtensionId,
    string? CargoExtensionName,
    string? TrackingUrlTemplate,
    bool IsAutoCreated,
    DateTime? LastSeenDate);

/// <summary>Uygulamadaki kargo firması (kargo kategorisindeki eklenti tanımı).</summary>
/// <param name="IsEnabledForCompany">Şirkette bu kargo eklentisi açık mı; açık olanlar listede önce gelir.</param>
public sealed record OrderSmsCargoOption(
    Guid ExtensionId,
    string Name,
    bool IsEnabledForCompany);

/// <summary>Seçili e-ticaret sitesinin kargo eşlemeleri ve seçilebilecek kargo firmaları.</summary>
/// <param name="SourceCompanyExtensionId">Ayarda seçili e-ticaret sitesi; seçilmediyse null ve liste boştur.</param>
public sealed record OrderSmsCargoMappingsResponse(
    Guid? SourceCompanyExtensionId,
    string? SourceName,
    List<OrderSmsCargoMappingResponse> Mappings,
    List<OrderSmsCargoOption> CargoOptions);

/// <summary>
/// Eşlemeyi kaydeder. <c>Id</c> boşsa yeni satır açılır (sitedeki kod ve ad zorunlu); doluysa yalnız uygulamadaki
/// kargo ve takip linki şablonu güncellenir.
/// </summary>
public sealed record SaveOrderSmsCargoMappingRequest(
    Guid? Id,
    string? ExternalCargoCode,
    string? ExternalCargoName,
    Guid? CargoExtensionId,
    string? TrackingUrlTemplate);

/// <summary>Eşleme satırını siler.</summary>
public sealed record DeleteOrderSmsCargoMappingRequest(Guid Id);
