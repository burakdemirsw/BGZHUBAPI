using System;

namespace Application.DTOs.ConversationNote;

public record ConversationNoteResponse(
    Guid Id,
    Guid ConversationId,
    Guid UserId,
    string UserName,
    string NoteText,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateConversationNoteRequest(
    Guid ConversationId,
    Guid UserId,
    string NoteText);

public record UpdateConversationNoteRequest(
    string NoteText);
