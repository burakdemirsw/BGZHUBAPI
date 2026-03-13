using System;

namespace Application.DTOs.Item;

public record CreateItemRequest(
    Guid ApplicationId,
    string Name,
    string ItemCode);
