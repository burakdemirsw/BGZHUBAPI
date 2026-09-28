using System;
using Application.DTOs.Common;

namespace Extension.Application.DTOs.Verification;

/// <summary>
/// Doğrulama kodu listeleme isteği. <see cref="PaginationRequest.SearchTerm"/> belge numarasında
/// ve kodun kendisinde arar.
/// </summary>
public sealed record VerificationCodePagedRequest(
    PaginationRequest Pagination,
    Guid? ExtensionId = null,
    string? ReferenceNumber = null,
    bool? IsActive = null);
