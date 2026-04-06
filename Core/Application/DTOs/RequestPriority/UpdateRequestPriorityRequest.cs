namespace Application.DTOs.RequestPriority;

public record UpdateRequestPriorityRequest(
    string Name,
    string Description,
    bool IsDefault,
    bool IsBlocked);
