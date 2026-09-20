using System;

namespace Ai.Application.DTOs.AiModel;

public record AiModelResponse(
    Guid Id,
    Guid AiProviderId,
    int PriorityOrder,
    string Name,
    string ModelCode,
    int? ContextWindow,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiModelRequest(
    Guid AiProviderId,
    int PriorityOrder,
    string Name,
    string ModelCode,
    int? ContextWindow);

public record UpdateAiModelRequest(
    Guid AiProviderId,
    int PriorityOrder,
    string Name,
    string ModelCode,
    int? ContextWindow,
    bool IsBlocked);
