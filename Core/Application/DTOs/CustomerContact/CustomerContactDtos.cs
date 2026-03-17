using System;

namespace Application.DTOs.CustomerContact;

public record CustomerContactResponse(
    Guid Id,
    Guid CustomerId,
    Guid ContactTypeId,
    string Value,
    bool IsDefault,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerContactRequest(
    Guid CustomerId,
    Guid ContactTypeId,
    string Value,
    bool IsDefault);

public record UpdateCustomerContactRequest(
    Guid CustomerId,
    Guid ContactTypeId,
    string Value,
    bool IsDefault,
    bool IsBlocked);
