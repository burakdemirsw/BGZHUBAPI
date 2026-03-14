using System;

namespace Application.DTOs.UserRequest;

public record UpdateUserRequestRequest(
    Guid? AssignedUserId,
    Guid CategoryId,
    Guid StatusId,
    Guid PriorityId,
    string Subject,
    string Description,
    bool IsBlocked);
