using System;

namespace Application.DTOs.CustomerDescription;

public record CustomerDescriptionResponse(
    Guid Id,
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerDescriptionRequest(
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description);

public record UpdateCustomerDescriptionRequest(
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description);
