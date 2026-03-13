using System;

namespace Application.DTOs.Item;

public record ItemResponse(
    Guid Id,
    Guid ApplicationId,
    string Name,
    string ItemCode,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
