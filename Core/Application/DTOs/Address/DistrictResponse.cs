using System;

namespace Application.DTOs.Address;

public record DistrictResponse(
    Guid Id,
    Guid CityId,
    string Name,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
