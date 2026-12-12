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
        string? Country,
        string? City,
        string? District,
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
        string? Country,
        string? City,
        string? District,
        string? Address,
        string? PostalCode,
        bool IsBlocked);

    /// <summary>Şirketler listesindeki kullanıcı sayısı: toplam ve aktif (engellenmemiş) kullanıcı.</summary>
    public record CompanyUserCountResponse(
        Guid CompanyId,
        int UserCount,
        int ActiveUserCount);

    /// <summary>Oturumdaki kullanıcı bütün şirketleri yönetebilir mi (Sistem Yöneticisi).</summary>
    public record CompanyAccessResponse(bool CanManageAllCompanies);

    public record CompanyListDto(
        Guid Id,
        string Name,
        string? TaxNumber,
        string? Phone,
        string? Email,
        string? City,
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
        string? Country,
        string? City,
        string? District,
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
        string? Country,
        string? City,
        string? District,
        string? Address,
        string? PostalCode,
        bool IsBlocked);
}
