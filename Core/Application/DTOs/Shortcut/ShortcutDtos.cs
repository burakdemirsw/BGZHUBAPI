using System;

namespace Application.DTOs.Shortcut;

// ══════════════════════════════════════
//  SHORTCUT TYPE
// ══════════════════════════════════════

public record ShortcutTypeResponse(
    Guid Id,
    Guid UserId,
    string Name,
    string? Description,
    string? ColorCode,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateShortcutTypeRequest(
    Guid UserId,
    string Name,
    string? Description,
    string? ColorCode);

public record UpdateShortcutTypeRequest(
    string Name,
    string? Description,
    string? ColorCode,
    bool IsBlocked);

// ══════════════════════════════════════
//  SHORTCUT
// ══════════════════════════════════════

public record ShortcutResponse(
    Guid Id,
    Guid UserId,
    Guid CompanyId,
    Guid? ShortcutTypeId,
    string? ShortcutTypeName,
    string Name,
    string ShortCode,
    string Content,
    bool IsShared,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateShortcutRequest(
    Guid UserId,
    Guid CompanyId,
    Guid? ShortcutTypeId,
    string Name,
    string ShortCode,
    string Content,
    bool IsShared);

public record UpdateShortcutRequest(
    Guid? ShortcutTypeId,
    string Name,
    string ShortCode,
    string Content,
    bool IsShared,
    bool IsBlocked);
