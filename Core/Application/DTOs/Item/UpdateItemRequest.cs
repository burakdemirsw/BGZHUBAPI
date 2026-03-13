using System;

namespace Application.DTOs.Item;

public record UpdateItemRequest(
    Guid IntegrationId,
    string Name,
    string ItemCode,
    bool IsBlocked);
