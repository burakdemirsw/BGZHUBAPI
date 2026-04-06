using System;

namespace Application.DTOs.RequestPriority;

public record RequestPriorityResponse(
    Guid Id,
    string Name,
    string Description,
    bool IsDefault,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
