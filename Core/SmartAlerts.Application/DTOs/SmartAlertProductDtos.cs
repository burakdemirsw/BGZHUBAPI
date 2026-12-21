using System;
using System.Collections.Generic;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uyarı için seçilebilecek ürünlerin sayfası.</summary>
/// <param name="SearchTerm">Ürün adı, stok kodu ya da barkod; boşlukla ayrılan her kelime aranır.</param>
public sealed record SmartAlertProductPagedRequest(int PageNumber = 1, int PageSize = 20, string? SearchTerm = null);

/// <summary>
/// İzlenen sitedeki ürün ya da ürünün bir varyasyonu (grupta / otomasyonda seçili olan). <see cref="VariantId"/> boşsa ürünün
/// bütün varyasyonları seçilidir; doluysa stok kodu ve stok o varyasyonundur.
/// </summary>
/// <param name="Id">Ürün.</param>
/// <param name="StockCode">Aynı adlı ürünleri (renkleri) ayırt eden stok kodu; site okunmadan boştur.</param>
/// <param name="SourceName">Ürünün sitesi.</param>
/// <param name="IsActive">Ürün (varyasyon seçiliyse varyasyon) sitede satışta mı.</param>
/// <param name="IsRemoved">Ürün (ya da varyasyon) artık sitede yok; seçili kalsa da uyarı vermez.</param>
/// <param name="VariantId">Seçilen varyasyon; boşsa ürünün bütün varyasyonları.</param>
/// <param name="VariantLabel">Varyasyonun adı (ör. "Kahve / 38").</param>
public sealed record SmartAlertProductResponse(
    Guid Id,
    string Name,
    string? StockCode,
    string? SourceName,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved,
    Guid? VariantId = null,
    string? VariantLabel = null);

/// <summary>Ürün seçme penceresindeki ürün ve varyasyonları (sitedeki sırayla, siteden kalkanlar hariç).</summary>
public sealed record SmartAlertPickerProductResponse(
    Guid Id,
    string Name,
    string? StockCode,
    string? SourceName,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved,
    List<SmartAlertProductVariantResponse> Variants);

/// <summary>Ürünün varyasyonu (beden / renk).</summary>
/// <param name="Label">Özellik değerleri (ör. "Kahve / 38").</param>
/// <param name="IsActive">Varyasyon sitede satışta mı.</param>
public sealed record SmartAlertProductVariantResponse(
    Guid Id,
    string Label,
    string? StockCode,
    string? Barcode,
    int StockQuantity,
    bool IsActive);

/// <summary>Ürünün listelerde gösterilen bilgileri.</summary>
public sealed record SmartAlertProductSummary(
    Guid Id,
    Guid CompanyExtensionId,
    string Name,
    string? StockCode,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved);

/// <summary>Varyasyonun listelerde gösterilen bilgileri.</summary>
/// <param name="IsActive">Varyasyon sitede satışta mı (ürünün kendisine bakılmaz).</param>
/// <param name="SortOrder">Sitedeki sırası.</param>
public sealed record SmartAlertProductVariantSummary(
    Guid Id,
    Guid ProductId,
    string Label,
    string? StockCode,
    string? Barcode,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved,
    int SortOrder);

/// <summary>Sitedeki varyasyon numarasıyla bulunan varyasyon ve ürünü (siparişin satırı varyantı gösteren site, Shopify).</summary>
/// <param name="ExternalProductId">Ürünün sitedeki numarası; ürün siteden bununla yeniden okunur.</param>
public sealed record SmartAlertVariantRef(Guid VariantId, Guid ProductId, string ExternalProductId);
