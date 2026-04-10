using System;

namespace Application.DTOs.QdrantCollection;

public record QdrantCollectionResponse(
    Guid Id,
    Guid CompanyId,
    string CollectionName,
    string CollectionType,
    int EmbeddingDimension,
    long PointCount,
    bool IsActive,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateQdrantCollectionRequest(
    Guid CompanyId,
    string CollectionType,
    int EmbeddingDimension = 512);

public record UpdateQdrantCollectionRequest(
    bool IsActive,
    bool IsBlocked);
