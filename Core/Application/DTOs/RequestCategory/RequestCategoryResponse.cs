using System;

namespace Application.DTOs.RequestCategory;

public record RequestCategoryResponse(
    Guid Id,
    string Name,
    string Description,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);
