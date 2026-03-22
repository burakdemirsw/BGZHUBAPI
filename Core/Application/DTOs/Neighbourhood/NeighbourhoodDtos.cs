using System;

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
