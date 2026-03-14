using System;

namespace Application.DTOs.AiModel;

public record AiModelResponse(
    Guid Id,
    Guid AiProviderId,
    string Name,
    string ModelCode,
    int? InputTokenLimit,
    int? OutputTokenLimit,
    int? ContextWindow,
    decimal? InputPrice,
    decimal? OutputPrice,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAiModelRequest(
    Guid AiProviderId,
    string Name,
    string ModelCode,
    int? InputTokenLimit,
    int? OutputTokenLimit,
    int? ContextWindow,
    decimal? InputPrice,
    decimal? OutputPrice);

public record UpdateAiModelRequest(
    Guid AiProviderId,
    string Name,
    string ModelCode,
    int? InputTokenLimit,
    int? OutputTokenLimit,
    int? ContextWindow,
    decimal? InputPrice,
    decimal? OutputPrice,
    bool IsBlocked);
