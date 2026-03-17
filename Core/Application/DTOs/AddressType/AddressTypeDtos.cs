using System;

namespace Application.DTOs.AddressType;

public record AddressTypeResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAddressTypeRequest(
    string Name,
    string? Description);

public record UpdateAddressTypeRequest(
    string Name,
    string? Description,
    bool IsBlocked);
