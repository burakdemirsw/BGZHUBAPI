using System;

namespace Application.DTOs.Item;

public record CreateItemRequest(
    Guid IntegrationId,
    string Name,
    string ItemCode);
