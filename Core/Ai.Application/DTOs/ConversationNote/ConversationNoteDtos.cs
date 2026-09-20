using System;

namespace Ai.Application.DTOs.ConversationNote;

public record ConversationNoteResponse(
    Guid Id,
    Guid ConversationId,
    Guid UserId,
    Guid CompanyId,
    string UserName,
    string NoteText,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationNoteRequest(
    Guid ConversationId,
    Guid UserId,
    Guid CompanyId,
    string NoteText);

public record UpdateConversationNoteRequest(
    string NoteText);
