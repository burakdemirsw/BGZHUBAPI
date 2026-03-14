using System;

namespace Application.DTOs.UserRequest;

public record CreateUserRequestRequest(
    Guid UserId,
    Guid CategoryId,
    Guid PriorityId,
    string Subject,
    string Description);
