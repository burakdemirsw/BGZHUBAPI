using System;

namespace Application.DTOs.UserRequestMessage;

public record CreateUserRequestMessageRequest(
    Guid RequestId,
    Guid SenderUserId,
    string Message);
