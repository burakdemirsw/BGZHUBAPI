using System;

namespace Application.DTOs.Address;

public record CountryResponse(
    Guid Id,
    string Name,
    string Code,
    string PhoneCode,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
