using System;

namespace Application.DTOs.UserRequest;

public record UserRequestResponse(
    Guid Id,
    Guid IntegrationId,
    Guid UserId,
    Guid? AssignedUserId,
    Guid CategoryId,
    Guid StatusId,
    Guid PriorityId,
    string RequestNo,
    string Subject,
    string Description,
    DateTime? ClosedDate,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate,
    string CategoryName,
    string StatusName,
    string PriorityName,
    string UserName,
    string AssignedUserName);
