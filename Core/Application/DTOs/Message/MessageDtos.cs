using System;

namespace Application.DTOs.Message;

public record MessageResponse(
    Guid Id,
    Guid? ConversationId,
    string? PlatformMessageId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? Source,
    bool IsRead,
    Guid? CreatedUserId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateMessageRequest(
    Guid? ConversationId,
    string? PlatformMessageId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? Source,
    Guid? CreatedUserId);

public record UpdateMessageRequest(
    Guid? ConversationId,
    string? PlatformMessageId,
    string? MessageContent,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? Source,
    bool IsRead,
    Guid? CreatedUserId);
