using System;

namespace Application.DTOs.Message;

public record MessageResponse(
    Guid Id,
    Guid? ConversationId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? Source,
    bool IsRead,
    Guid? CreatedUserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateMessageRequest(
    Guid? ConversationId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? Source,
    Guid? CreatedUserId);

public record UpdateMessageRequest(
    Guid? ConversationId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? Source,
    bool IsRead,
    Guid? CreatedUserId);
