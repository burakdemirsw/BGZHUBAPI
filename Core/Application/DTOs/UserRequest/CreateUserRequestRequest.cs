using System;

namespace Application.DTOs.UserRequest;

public record CreateUserRequestRequest(
    Guid UserId,
    Guid CategoryId,
    string Subject,
    string Description);
