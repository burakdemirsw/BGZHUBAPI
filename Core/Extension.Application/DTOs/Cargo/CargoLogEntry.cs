using System;

namespace Extension.Application.DTOs.Cargo;

/// <summary>
/// Tek bir kargo oluşturma/iptal denemesinin log kaydı.
/// </summary>
public sealed record CargoLogEntry(
    Guid CompanyId,
    string ProviderCode,
    string OperationCode,
    string? OrderNumber,
    string? ReferenceId,
    bool IsSuccess,
    string? TrackingNumber,
    string? ErrorCode,
    string? ErrorMessage,
    string? RequestJson,
    string? ResponseJson,
    long DurationMs);
