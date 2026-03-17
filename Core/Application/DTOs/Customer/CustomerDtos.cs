using System;

namespace Application.DTOs.Customer;

// ══════════════════════════════════════
//  CUSTOMER
// ══════════════════════════════════════

public record CustomerResponse(
    Guid Id,
    Guid UserId,
    Guid SocialMediaAccountId,
    string? PlatformAccountId,
    byte Status,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    string? PlatformAccountId);

public record UpdateCustomerRequest(
    Guid UserId,
    Guid SocialMediaAccountId,
    string? PlatformAccountId,
    byte Status,
    bool IsBlocked);

// ══════════════════════════════════════
//  CONVERSATION
// ══════════════════════════════════════

public record ConversationResponse(
    Guid Id,
    Guid SocialMediaAccountId,
    Guid? CustomerId,
    string CustomerPlatformAccountId,
    string? CustomerPlatformUsername,
    string? CustomerPlatformName,
    DateTime? LastMessageDate,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationRequest(
    Guid SocialMediaAccountId,
    Guid? CustomerId,
    string CustomerPlatformAccountId,
    string? CustomerPlatformUsername,
    string? CustomerPlatformName);

public record UpdateConversationRequest(
    Guid SocialMediaAccountId,
    Guid? CustomerId,
    string CustomerPlatformAccountId,
    string? CustomerPlatformUsername,
    string? CustomerPlatformName,
    DateTime? LastMessageDate,
    bool IsBlocked,
    bool IsArchived,
    bool IsLocked);
