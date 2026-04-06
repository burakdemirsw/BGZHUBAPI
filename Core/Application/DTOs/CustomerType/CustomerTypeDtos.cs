using System;

namespace Application.DTOs.CustomerType;

public record CustomerTypeResponse(
    Guid Id,
    string CustomerTypeCode,
    string? CustomerTypeDescription,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerTypeRequest(
    string CustomerTypeCode,
    string? CustomerTypeDescription);

public record UpdateCustomerTypeRequest(
    string CustomerTypeCode,
    string? CustomerTypeDescription,
    bool IsActive);
