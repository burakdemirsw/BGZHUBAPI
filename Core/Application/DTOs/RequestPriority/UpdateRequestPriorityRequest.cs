namespace Application.DTOs.RequestPriority;

public record UpdateRequestPriorityRequest(
    string Name,
    string Description,
    bool IsBlocked);
