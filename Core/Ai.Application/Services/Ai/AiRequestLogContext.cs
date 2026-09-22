using System;

namespace Ai.Application.Services;

/// <summary>
/// OpenAI isteğinin loglanması için gerekli bağlam bilgileri.
/// </summary>
public record AiRequestLogContext(
    Guid CompanyId,
    Guid? UserId = null,
    Guid? ConversationId = null,
    Guid? AssistantId = null,
    string? Provider = null,
    bool IsFallbackAttempt = false,
    string? FallbackFromProvider = null);
