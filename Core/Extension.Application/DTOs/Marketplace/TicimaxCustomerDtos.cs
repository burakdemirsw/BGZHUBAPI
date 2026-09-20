using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Ticimax üye (müşteri) select sorgu parametreleri. Tüm filtreler opsiyoneldir.
/// </summary>
/// <param name="CustomerId">Ticimax üye ID'si.</param>
/// <param name="Email">E-posta adresi (tam eşleşme).</param>
/// <param name="Phone">Telefon / cep telefonu (içerir araması).</param>
/// <param name="CustomerCode">Ticimax müşteri kodu (ERP eşleşmesi için).</param>
/// <param name="IncludeAddresses">true ise her üye için adresler ayrıca sorgulanır (üye başına ek servis çağrısı).</param>
public sealed record TicimaxCustomerQuery(
    int? CustomerId = null,
    string? Email = null,
    string? Phone = null,
    string? CustomerCode = null,
    bool IncludeAddresses = false,
    int Page = 1,
    int PageSize = 20);

/// <summary>
/// Ticimax üye kaydının sadeleştirilmiş hali. Ticimax'ın varsayılan (0001-01-01) tarihleri null olarak döner.
/// </summary>
public sealed record TicimaxCustomerResponse(
    int Id,
    string? FirstName,
    string? LastName,
    string? Email,
    string? Phone,
    string? MobilePhone,
    string? CustomerCode,
    bool IsActive,
    bool IsApproved,
    string? City,
    string? District,
    DateTime? BirthDate,
    DateTime? RegistrationDate,
    DateTime? LastLoginDate,
    string? MemberType,
    string? MembershipType,
    bool HasEmailPermission,
    bool HasSmsPermission,
    int LoyaltyPoints,
    List<TicimaxCustomerAddressResponse> Addresses);

/// <summary>
/// Ticimax üye adresi.
/// </summary>
public sealed record TicimaxCustomerAddressResponse(
    int Id,
    string? Title,
    string? RecipientName,
    string? RecipientPhone,
    string? Address,
    string? City,
    string? District,
    string? PostalCode,
    string? Country,
    string? CompanyName,
    bool IsCorporate,
    string? TaxOffice,
    string? TaxNumber,
    bool IsActive);
