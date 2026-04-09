using System;

namespace Application.DTOs.QdrantSetting;

public record QdrantSettingResponse(
    Guid Id,
    string Host,
    int Port,
    string ApiKey,
    bool UseHttps,
    string CollectionName,
    int EmbeddingDimension,
    bool IsActive,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateQdrantSettingRequest(
    string Host,
    int Port,
    string ApiKey,
    bool UseHttps,
    string CollectionName,
    int EmbeddingDimension,
    bool IsActive);

public record UpdateQdrantSettingRequest(
    string Host,
    int Port,
    string ApiKey,
    bool UseHttps,
    string CollectionName,
    int EmbeddingDimension,
    bool IsActive,
    bool IsBlocked);
