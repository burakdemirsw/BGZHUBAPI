using System;

namespace Application.DTOs.CustomerAddress;

public record CustomerAddressResponse(
    Guid Id,
    Guid CustomerId,
    Guid AddressTypeId,
    Guid CountryId,
    Guid CityId,
    Guid? DistrictId,
    string AddressLine,
    string? PostalCode,
    bool IsDefault,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerAddressRequest(
    Guid CustomerId,
    Guid AddressTypeId,
    Guid CountryId,
    Guid CityId,
    Guid? DistrictId,
    string AddressLine,
    string? PostalCode,
    bool IsDefault);

public record UpdateCustomerAddressRequest(
    Guid CustomerId,
    Guid AddressTypeId,
    Guid CountryId,
    Guid CityId,
    Guid? DistrictId,
    string AddressLine,
    string? PostalCode,
    bool IsDefault,
    bool IsBlocked);
