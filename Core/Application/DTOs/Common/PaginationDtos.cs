using System;
using System.Collections.Generic;

namespace Application.DTOs.Common;

/// <summary>
/// Sayfalama için istek parametreleri.
/// </summary>
public record PaginationRequest(
    Guid CompanyId,
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? SortBy = null,
    bool SortDescending = false);

/// <summary>
/// Şirket bağımsız sayfalama için istek parametreleri (Admin kullanımı).
/// </summary>
public record AdminPaginationRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? SortBy = null,
    bool SortDescending = false);

/// <summary>
/// Sayfalanmış sonuç wrapper'ı.
/// </summary>
public record PagedResult<T>(
    List<T> Items,
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasPreviousPage,
    bool HasNextPage)
{
    public static PagedResult<T> Create(List<T> items, int pageNumber, int pageSize, int totalCount)
    {
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return new PagedResult<T>(
            items,
            pageNumber,
            pageSize,
            totalCount,
            totalPages,
            pageNumber > 1,
            pageNumber < totalPages);
    }
}
