using System;

namespace Application.DTOs.AiProvider;

public record AiProviderResponse(
    Guid Id,
    string FirmDescription,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiProviderRequest(
    string FirmDescription);

public record UpdateAiProviderRequest(
    string FirmDescription,
    bool IsBlocked);
