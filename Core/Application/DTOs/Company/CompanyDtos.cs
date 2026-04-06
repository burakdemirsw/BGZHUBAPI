using System;

namespace Application.DTOs.Company
{
    public record CompanyResponse(
        Guid Id,
        string Name,
        string? TaxNumber,
        string? TaxOffice,
        string? TradeRegisterNo,
        string? MersisNo,
        string? Phone,
        string? Email,
        string? Website,
        string? LogoUrl,
        Guid? CountryId,
        string? CountryName,
        Guid? CityId,
        string? CityName,
        Guid? DistrictId,
        string? DistrictName,
        Guid? NeighbourhoodId,
        string? NeighbourhoodName,
        string? Address,
        string? PostalCode,
        bool IsBlocked,
        DateTime CreatedDate,
        DateTime UpdatedDate);

    public record CompanyDto(
        Guid Id,
        string Name,
        string? TaxNumber,
        string? TaxOffice,
        string? TradeRegisterNo,
        string? MersisNo,
        string? Phone,
        string? Email,
        string? Website,
        string? LogoUrl,
        Guid? CountryId,
        string? CountryName,
        Guid? CityId,
        string? CityName,
        Guid? DistrictId,
        string? DistrictName,
        Guid? NeighbourhoodId,
        string? NeighbourhoodName,
        string? Address,
        string? PostalCode,
        bool IsBlocked);

    public record CompanyListDto(
        Guid Id,
        string Name,
        string? TaxNumber,
        string? Phone,
        string? Email,
        string? CityName,
        bool IsBlocked);

    public record CreateCompanyRequest(
        string Name,
        string? TaxNumber,
        string? TaxOffice,
        string? TradeRegisterNo,
        string? MersisNo,
        string? Phone,
        string? Email,
        string? Website,
        string? LogoUrl,
        Guid? CountryId,
        Guid? CityId,
        Guid? DistrictId,
        Guid? NeighbourhoodId,
        string? Address,
        string? PostalCode);

    public record UpdateCompanyRequest(
        string Name,
        string? TaxNumber,
        string? TaxOffice,
        string? TradeRegisterNo,
        string? MersisNo,
        string? Phone,
        string? Email,
        string? Website,
        string? LogoUrl,
        Guid? CountryId,
        Guid? CityId,
        Guid? DistrictId,
        Guid? NeighbourhoodId,
        string? Address,
        string? PostalCode,
        bool IsBlocked);
}
