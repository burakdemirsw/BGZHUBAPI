using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Şirketin ürün grupları ve sınırlar.</summary>
/// <param name="MaxGroups">Şirketin kurabileceği en fazla grup.</param>
/// <param name="MaxProducts">Bir gruptaki en fazla seçim (ürün ya da varyasyon).</param>
public sealed record SmartAlertProductGroupListResponse(
    List<SmartAlertProductGroupSummaryResponse> Groups,
    int MaxGroups,
    int MaxProducts);

/// <summary>Listedeki ürün grubu.</summary>
/// <param name="ProductCount">Gruptaki seçim sayısı: ürünler ve tek tek seçilen varyasyonlar (sitede artık olmayanlar dahil).</param>
/// <param name="AutomationNames">Grubu kullanan otomasyonların adı; dolu grup silinmez.</param>
public sealed record SmartAlertProductGroupSummaryResponse(
    Guid Id,
    string Name,
    int ProductCount,
    List<string> AutomationNames,
    DateTime UpdatedDate);

/// <summary>Grubun ürünleriyle birlikte hâli (düzenleme penceresi için).</summary>
/// <param name="Products">Gruptaki ürünler ve varyasyonlar, ada göre.</param>
public sealed record SmartAlertProductGroupResponse(
    Guid Id,
    string Name,
    List<SmartAlertProductResponse> Products,
    List<string> AutomationNames);

/// <summary>Otomasyonun izlediği grup (otomasyonun yanıtında).</summary>
public sealed record SmartAlertProductGroupRef(Guid Id, string Name, int ProductCount);

/// <summary>Grubu kurar (<see cref="Id"/> boş) ya da düzenler.</summary>
/// <param name="Name">Şirkette tekil.</param>
/// <param name="ProductIds">Bütün varyasyonlarıyla gruptaki ürünler; listede olmayan ürün gruptan çıkar.</param>
/// <param name="VariantIds">
/// Tek tek seçilen varyasyonlar (ürünün yalnız bazı bedenleri / renkleri); listede olmayan varyasyon gruptan çıkar. Ürünü
/// <see cref="ProductIds"/>'te de olan varyasyon yok sayılır.
/// </param>
public sealed record SaveSmartAlertProductGroupRequest(Guid? Id, string? Name, List<Guid>? ProductIds, List<Guid>? VariantIds = null);

/// <summary>Grubu siler; otomasyonda kullanılan grup silinmez.</summary>
public sealed record DeleteSmartAlertProductGroupRequest(Guid Id);
