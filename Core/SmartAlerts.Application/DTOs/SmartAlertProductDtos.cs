using System;

namespace SmartAlerts.Application.DTOs;

/// <summary>Uyarı için seçilebilecek ürünlerin sayfası.</summary>
/// <param name="SearchTerm">Ürün adı, stok kodu ya da barkod; boşlukla ayrılan her kelime aranır.</param>
public sealed record SmartAlertProductPagedRequest(int PageNumber = 1, int PageSize = 20, string? SearchTerm = null);

/// <summary>İzlenen sitedeki ürün; uyarı için elle seçilir.</summary>
/// <param name="StockCode">Aynı adlı ürünleri (renkleri) ayırt eden stok kodu; site okunmadan boştur.</param>
/// <param name="SourceName">Ürünün sitesi.</param>
/// <param name="IsActive">Ürün sitede satışta mı.</param>
/// <param name="IsRemoved">Ürün artık sitede yok; seçili kalsa da uyarı vermez.</param>
public sealed record SmartAlertProductResponse(
    Guid Id,
    string Name,
    string? StockCode,
    string? SourceName,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved);

/// <summary>Ürünün listelerde gösterilen bilgileri.</summary>
public sealed record SmartAlertProductSummary(
    Guid Id,
    Guid CompanyExtensionId,
    string Name,
    string? StockCode,
    int StockQuantity,
    bool IsActive,
    bool IsRemoved);
