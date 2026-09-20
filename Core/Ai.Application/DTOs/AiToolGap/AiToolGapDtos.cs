using System;
using Domain.Enums;

namespace Ai.Application.DTOs.AiToolGap;

// ══════════════════════════════════════
//  AI TOOL GAP REASON
// ══════════════════════════════════════

public record AiToolGapReasonResponse(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    bool IsActive,
    int SortOrder,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Code kodla eşleştiği için güncellenmez; ad/açıklama/sıra ve kaydın açık olup olmadığı yönetilir.
/// </summary>
public record UpdateAiToolGapReasonRequest(
    string Name,
    string? Description,
    bool IsActive,
    int SortOrder);

// ══════════════════════════════════════
//  AI TOOL GAP
// ══════════════════════════════════════

public record AiToolGapResponse(
    Guid Id,
    Guid AiToolGapReasonId,
    string ReasonCode,
    string ReasonName,
    Guid CompanyId,
    Guid? ExtensionId,
    string? ExtensionCode,
    Guid ConversationId,
    Guid UserMessageId,
    Guid? UserId,
    Guid? AssistantId,
    string RequestText,
    string? ToolName,
    string? ToolArgumentsJson,
    string? ErrorMessage,
    string? ContextJson,
    bool IsResolved,
    DateTime? ResolvedDate,
    string? ResolutionNote,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>
/// Filtreler opsiyoneldir; SearchTerm talep metni ve tool adında aranır. Sıralama en yeni kayıt önce.
/// </summary>
public record AiToolGapPagedRequest(
    Guid? CompanyId = null,
    Guid? AiToolGapReasonId = null,
    Guid? ExtensionId = null,
    bool? IsResolved = null,
    string? SearchTerm = null,
    int PageNumber = 1,
    int PageSize = 20);

public record UpdateAiToolGapRequest(
    bool IsResolved,
    string? ResolutionNote);

/// <summary>
/// AI chat akışının açtığı kayıt. Aynı mesaj + tür + tool için ikinci kayıt açılmaz.
/// </summary>
public record RecordAiToolGapRequest(
    AiToolGapReasonCode ReasonCode,
    Guid CompanyId,
    Guid? ExtensionId,
    Guid ConversationId,
    Guid UserMessageId,
    Guid? UserId,
    Guid? AssistantId,
    string RequestText,
    string? ToolName = null,
    string? ToolArgumentsJson = null,
    string? ErrorMessage = null,
    string? ContextJson = null);
