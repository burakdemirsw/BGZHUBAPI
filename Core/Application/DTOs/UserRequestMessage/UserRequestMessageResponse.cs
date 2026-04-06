using System;

namespace Application.DTOs.UserRequestMessage;

public record UserRequestMessageResponse(
    Guid Id,
    Guid RequestId,
    Guid SenderUserId,
    string Message,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string SenderUserName,
    string From);
