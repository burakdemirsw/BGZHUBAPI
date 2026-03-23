using System;
using System.Collections.Generic;

namespace Application.DTOs.Neighbourhood;

public record NeighbourhoodResponse(
    Guid Id,
    Guid DistrictId,
    string Name,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateNeighbourhoodRequest(
    Guid DistrictId,
    string Name,
    bool IsActive = true);

public record UpdateNeighbourhoodRequest(
    Guid DistrictId,
    string Name,
    bool IsActive);

/// <summary>
/// CSV/TSV dosyasından toplu mahalle aktarım sonucu.
/// </summary>
public record NeighbourhoodImportResult(
    int TotalRows,
    int Imported,
    int Skipped,
    int Failed,
    List<string> Errors);
