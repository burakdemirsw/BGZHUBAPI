using System;

namespace Application.DTOs.CustomerType;

public record CustomerTypeResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerTypeRequest(
    string Name,
    string? Description);

public record UpdateCustomerTypeRequest(
    string Name,
    string? Description,
    bool IsBlocked);
