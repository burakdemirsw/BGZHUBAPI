using System;

namespace Application.DTOs.CustomerDescription;

public record CustomerDescriptionResponse(
    Guid Id,
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description,
    string? TaxNumber,
    string? TaxOfficeCode,
    bool IsIndividualCustomer,
    string? IdentityNumber,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerDescriptionRequest(
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description,
    string? TaxNumber,
    string? TaxOfficeCode,
    bool IsIndividualCustomer,
    string? IdentityNumber);

public record UpdateCustomerDescriptionRequest(
    Guid CustomerId,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description,
    string? TaxNumber,
    string? TaxOfficeCode,
    bool IsIndividualCustomer,
    string? IdentityNumber);
