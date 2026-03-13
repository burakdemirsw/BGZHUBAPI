using System;

namespace Application.DTOs.Address;

public record CityResponse(
    Guid Id,
    Guid CountryId,
    string Name,
    string Code,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
