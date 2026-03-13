using System;

namespace Application.DTOs.Message;

public record MessageResponse(
    Guid Id,
    Guid? AssignedUserId,
    Guid? ReplyUserId,
    string SocialMediaId,
    string? MessageId,
    int ConversationId,
    string ThreadId,
    string? MessageContent,
    string FromId,
    string? FromUsername,
    string FromName,
    string ToId,
    string ToName,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? MessageType,
    bool IsRead,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateMessageRequest(
    Guid? AssignedUserId,
    Guid? ReplyUserId,
    string SocialMediaId,
    string? MessageId,
    int ConversationId,
    string ThreadId,
    string? MessageContent,
    string FromId,
    string? FromUsername,
    string FromName,
    string ToId,
    string ToName,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? MessageType);

public record UpdateMessageRequest(
    Guid? AssignedUserId,
    Guid? ReplyUserId,
    string SocialMediaId,
    string? MessageId,
    int ConversationId,
    string ThreadId,
    string? MessageContent,
    string FromId,
    string? FromUsername,
    string FromName,
    string ToId,
    string ToName,
    string? File,
    string? FileType,
    string? StoryUrl,
    string? MessageType,
    bool IsRead,
    bool IsBlocked);
