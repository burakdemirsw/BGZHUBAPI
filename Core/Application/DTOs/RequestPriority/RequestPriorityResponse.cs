using System;

namespace Application.DTOs.RequestPriority;

public record RequestPriorityResponse(
    Guid Id,
    string Name,
    string Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
