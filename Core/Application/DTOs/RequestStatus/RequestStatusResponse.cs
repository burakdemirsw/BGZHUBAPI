using System;

namespace Application.DTOs.RequestStatus;

public record RequestStatusResponse(
    Guid Id,
    string Name,
    string Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
