namespace Application.DTOs.RequestCategory;

public record UpdateRequestCategoryRequest(
    string Name,
    string Description,
    bool IsBlocked);
