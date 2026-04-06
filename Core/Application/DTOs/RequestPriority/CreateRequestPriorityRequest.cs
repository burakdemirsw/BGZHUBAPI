namespace Application.DTOs.RequestPriority;

public record CreateRequestPriorityRequest(
    string Name,
    string Description,
    bool IsDefault = false);
