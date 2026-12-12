using System;

namespace Storefront.Application.DTOs.Knowledge;

/// <summary>Sohbetin cevap verirken kullandığı mağaza bilgisi (kargo, iade, ödeme, beden tablosu…).</summary>
public record StorefrontKnowledgeResponse(
    Guid Id,
    string Title,
    string Content,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Mağaza bilgisini ekler (Id yoksa) ya da günceller.</summary>
public record SaveStorefrontKnowledgeRequest(
    Guid? Id,
    string Title,
    string Content,
    int SortOrder,
    bool IsActive);

/// <summary>Mağaza bilgisini siler.</summary>
public record DeleteStorefrontKnowledgeRequest(Guid Id);
