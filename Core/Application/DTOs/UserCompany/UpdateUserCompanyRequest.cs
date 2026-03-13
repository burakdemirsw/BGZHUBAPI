using System;

namespace Application.DTOs.UserCompany;

public record UpdateUserCompanyRequest(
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
    bool IsBlocked);
