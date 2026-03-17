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
    Guid? UserId,
    string? PlatformAccountId,
    string? CustomerAccountId,
    Guid? LastMessageId,
    DateTime LastMessageDate,
    bool IsRead,
    bool IsBlocked,
    bool? IsArchived,
    bool? IsLocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationRequest(
    Guid SocialMediaAccountId,
    Guid? CustomerId,
    Guid? UserId,
    string? PlatformAccountId,
    string? CustomerAccountId);

public record UpdateConversationRequest(
    Guid SocialMediaAccountId,
    Guid? CustomerId,
    Guid? UserId,
    string? PlatformAccountId,
    string? CustomerAccountId,
    Guid? LastMessageId,
    DateTime LastMessageDate,
    bool IsRead,
    bool IsBlocked,
    bool? IsArchived,
    bool? IsLocked);
