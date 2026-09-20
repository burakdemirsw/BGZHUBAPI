using System;

namespace Ai.Application.DTOs.AiProvider;

public record AiProviderResponse(
    Guid Id,
    string FirmDescription,
    string? PhotoUrl,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiProviderRequest(
    string FirmDescription,
    string? PhotoUrl);

public record UpdateAiProviderRequest(
    string FirmDescription,
    string? PhotoUrl,
    bool IsBlocked);
