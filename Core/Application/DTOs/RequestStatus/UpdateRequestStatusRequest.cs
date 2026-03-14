namespace Application.DTOs.RequestStatus;

public record UpdateRequestStatusRequest(
    string Name,
    string Description,
    bool IsBlocked);
