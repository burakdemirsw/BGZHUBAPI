using System;

namespace Application.DTOs.Item;

public record UpdateItemRequest(
    Guid ApplicationId,
    string Name,
    string ItemCode,
    bool IsBlocked);
