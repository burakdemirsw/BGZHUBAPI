using System;

namespace Application.DTOs.Ai;

/// <summary>
/// Channel kuyruğuna yazılan AI chat işleme talebi.
/// BackgroundService tarafından debounce uygulanarak işlenir.
/// </summary>
public record AiChatJob(
    Guid ConversationId,
    Guid CompanyId,
    Guid? UserId,
    Guid? AssistantId,
    DateTime EnqueuedAt
);
