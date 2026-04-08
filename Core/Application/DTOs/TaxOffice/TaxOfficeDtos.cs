using System;

namespace Application.DTOs.TaxOffice;

public record TaxOfficeResponse(
    Guid Id,
    string TaxOfficeDescription,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateTaxOfficeRequest(
    string TaxOfficeDescription);

public record UpdateTaxOfficeRequest(
    string TaxOfficeDescription,
    bool IsBlocked);
