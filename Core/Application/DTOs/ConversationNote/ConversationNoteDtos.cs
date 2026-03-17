using System;

namespace Application.DTOs.ConversationNote;

public record ConversationNoteResponse(
    Guid Id,
    Guid ConversationId,
    Guid NoteId,
    DateTime CreatedDate);

public record CreateConversationNoteRequest(
    Guid ConversationId,
    Guid NoteId);
