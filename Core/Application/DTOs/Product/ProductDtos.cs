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
    Guid? IntegrationUserId,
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
    Guid? IntegrationUserId);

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
    Guid? IntegrationUserId);

/// <summary>
/// ÃœrÃ¼n listeleme iÃ§in filtreleme parametreleri.
/// </summary>
public record ProductFilterRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? ItemCode = null,
    string? Barcode = null,
    string? Name = null,
    string? Brand = null,
    string? Category = null,
    decimal? MinPrice = null,
    decimal? MaxPrice = null,
    bool? IsActive = null,
    Guid? IntegrationUserId = null,
    Guid? CompanyId = null,
    string? SortBy = null,
    bool SortDescending = false);

