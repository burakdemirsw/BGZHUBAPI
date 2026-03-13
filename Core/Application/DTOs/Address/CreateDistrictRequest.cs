using System;

namespace Application.DTOs.Address;

public record CreateDistrictRequest(
    Guid CityId,
    string Name);
