using System;
using System.Collections.Generic;

namespace Application.DTOs.IntegrationCustomer;

/// <summary>
/// IntegrationCustomer response DTO.
/// </summary>
public record IntegrationCustomerResponse(
    Guid Id,
    Guid CompanyId,
    string? CompanyName,
    Guid IntegrationUserId,
    string? IntegrationDescription,
    string? IntegrationUserName,
    string? IntegrationUserLastName,
    Guid CustomerId,
    string? CustomerPlatformUsername,
    string? CustomerPlatformName,
    string CreatedUserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// IntegrationCustomer oluşturma isteği.
/// </summary>
public record CreateIntegrationCustomerRequest(
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid CustomerId,
    string CreatedUserId);

/// <summary>
/// IntegrationCustomer güncelleme isteği.
/// </summary>
public record UpdateIntegrationCustomerRequest(
    Guid CompanyId,
    Guid IntegrationUserId,
    Guid CustomerId);

/// <summary>
/// IntegrationCustomer toplu oluşturma isteği.
/// </summary>
public record BulkCreateIntegrationCustomerRequest(
    Guid CompanyId,
    Guid IntegrationUserId,
    List<Guid> CustomerIds,
    String CreatedUserId);

/// <summary>
/// IntegrationCustomer filtreleme parametreleri.
/// </summary>
public record IntegrationCustomerFilterRequest(
    int PageNumber = 1,
    int PageSize = 20,
    Guid? CompanyId = null,
    Guid? IntegrationUserId = null,
    Guid? CustomerId = null);
