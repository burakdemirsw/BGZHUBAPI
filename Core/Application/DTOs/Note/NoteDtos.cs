using System;

namespace Application.DTOs.Note;

public record NoteResponse(
    Guid Id,
    Guid UserId,
    string NoteText,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateNoteRequest(
    Guid UserId,
    string NoteText);

public record UpdateNoteRequest(
    Guid UserId,
    string NoteText,
    bool IsBlocked);
