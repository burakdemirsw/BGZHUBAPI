using System;

namespace Application.DTOs.Address;

public record CreateCityRequest(
    Guid CountryId,
    string Name,
    string Code);
