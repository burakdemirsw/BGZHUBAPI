using System;

namespace Application.DTOs.Product;

public record ProductResponse(
    Guid Id,
    string ProductCode,
    string Name,
    string? Description,
    string? ImageUrl,
    string? ProductUrl,
    string? Brand,
    string? Category,
    decimal? Price,
    decimal? SalePrice,
    string? Currency,
    string? Availability,
    string? Condition,
    string? ItemGroupId,
    string? Color,
    string? Size,
    string? AdditionalImages,
    bool IsActive,
    Guid? IntegrationId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateProductRequest(
    string ProductCode,
    string Name,
    string? Description,
    string? ImageUrl,
    string? ProductUrl,
    string? Brand,
    string? Category,
    decimal? Price,
    decimal? SalePrice,
    string? Currency,
    string? Availability,
    string? Condition,
    string? ItemGroupId,
    string? Color,
    string? Size,
    string? AdditionalImages,
    Guid? IntegrationId);

public record UpdateProductRequest(
    string ProductCode,
    string Name,
    string? Description,
    string? ImageUrl,
    string? ProductUrl,
    string? Brand,
    string? Category,
    decimal? Price,
    decimal? SalePrice,
    string? Currency,
    string? Availability,
    string? Condition,
    string? ItemGroupId,
    string? Color,
    string? Size,
    string? AdditionalImages,
    bool IsActive,
    Guid? IntegrationId);

/// <summary>
/// Ürün listeleme için filtreleme parametreleri.
/// </summary>
public record ProductFilterRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? Brand = null,
    string? Category = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    bool? IsActive = null,
    Guid? IntegrationId = null,
    string? SortBy = null,
    bool SortDescending = false);
