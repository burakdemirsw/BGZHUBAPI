using System;

namespace Application.DTOs.Address;

public record UpdateDistrictRequest(
    Guid CityId,
    string Name,
    bool IsBlocked);
