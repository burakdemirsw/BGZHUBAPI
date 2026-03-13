using System;

namespace Application.DTOs.Item;

public record UpdateItemRequest(
    string Name,
    string ItemCode,
    bool IsBlocked);
