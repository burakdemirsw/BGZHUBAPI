using System;
using System.Collections.Generic;

namespace Application.DTOs.Customer;

// ══════════════════════════════════════
//  CUSTOMER
// ══════════════════════════════════════

public record CustomerResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName);

public record UpdateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked);

/// <summary>
/// Müşteri filtreleme parametreleri.
/// </summary>
public record CustomerFilterRequest(
    int PageNumber = 1,
    int PageSize = 20,
    string? SearchTerm = null,
    string? PlatformName = null,
    byte? Status = null,
    bool? IsBlocked = null,
    Guid? UserId = null,
    Guid? SocialMediaAccountId = null,
    string? SortBy = null,
    bool SortDescending = false);

/// <summary>
/// İlişkili verilerle birlikte müşteri detay response'u.
/// </summary>
public record CustomerDetailResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    Guid CompanyId,
    string PlatformAccountId,
    string PlatformUsername,
    string PlatformName,
    byte Status,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    UserSummary? User,
    SocialMediaAccountSummary? SocialMediaAccount,
    CompanySummary? Company,
    List<CustomerAddressSummary> Addresses,
    List<CustomerContactSummary> Contacts,
    List<CustomerDescriptionSummary> Descriptions);

public record UserSummary(
    Guid Id,
    string? FirstName,
    string? LastName,
    string? Email);

public record SocialMediaAccountSummary(
    Guid Id,
    string? AccountName,
    string? Platform);

public record CompanySummary(
    Guid Id,
    string? Name);

public record CustomerAddressSummary(
    Guid Id,
    string AddressLine,
    string? PostalCode,
    bool IsDefault,
    bool IsBlocked);

public record CustomerContactSummary(
    Guid Id,
    Guid ContactTypeId,
    string Value,
    bool IsDefault,
    bool IsBlocked);

public record CustomerDescriptionSummary(
    Guid Id,
    string LangCode,
    string FirstName,
    string? LastName,
    string? Description,
    string? TaxNumber,
    string? TaxOfficeCode,
    bool IsIndividualCustomer,
    string? IdentityNumber);

// ══════════════════════════════════════
//  CONVERSATION
// ══════════════════════════════════════

public record ConversationResponse(
    Guid Id,
    Guid UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    Guid ConversationTypeId,
    string? CustomerName,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    bool IsEscalateToHuman,
    bool IsTest,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationRequest(
    Guid UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    Guid ConversationTypeId);

/// <summary>
/// Test sohbeti oluşturmak için istek modeli.
/// UserIntSmaId null ise otomatik oluşturulur.
/// </summary>
public record CreateTestConversationRequest(
    Guid CompanyId,
    string FirstName,
    string LastName,
    Guid? UserIntSmaId = null);

public record UpdateConversationRequest(
    Guid UserIntegrationUserSocialMediaAccountId,
    Guid CustomerId,
    Guid CompanyId,
    Guid ConversationTypeId,
    DateTime? LastMessageDate,
    bool IsFavorite,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    bool IsEscalateToHuman);


