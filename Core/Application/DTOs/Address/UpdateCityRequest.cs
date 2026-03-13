using System;

namespace Application.DTOs.Address;

public record UpdateCityRequest(
    Guid CountryId,
    string Name,
    string Code,
    bool IsBlocked);
