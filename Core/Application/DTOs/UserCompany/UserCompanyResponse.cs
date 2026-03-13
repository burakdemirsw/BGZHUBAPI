using System;

namespace Application.DTOs.UserCompany;

public record UserCompanyResponse(
    Guid Id,
    Guid UserId,
    Guid ApplicationId,
    string CompanyName,
    string TaxNumber,
    string TaxOffice,
    string? TradeRegisterNo,
    string? MersisNo,
    string? Phone,
    string? Email,
    string? Website,
    Guid CountryId,
    Guid CityId,
    Guid? DistrictId,
    string? Address,
    string? PostalCode,
    bool IsDefault,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
