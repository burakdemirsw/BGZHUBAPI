using System;

namespace Application.DTOs.Item;

public record CreateItemRequest(
    string Name,
    string ItemCode);
